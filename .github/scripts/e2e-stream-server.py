#!/usr/bin/env python3
# Serves the E2E stream folder the way `python3 -m http.server` does, with one addition: GET /slow.wav answers with
# a fixed-size silent WAV streamed at a fixed rate, so the download scenario can watch its row sit in "Downloading"
# long enough to swipe and cancel it. e2e-run.sh serves the folder through this script.
# Usage: e2e-stream-server.py <port> <directory>
import struct
import sys
import time
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer

SLOW_PATH = "/slow.wav"
SLOW_BYTES = 2 * 1024 * 1024  # The slow episode's size: 2 MB at the rate below is about 32 s of download.
SLOW_BYTES_PER_SECOND = 64 * 1024
CHUNK_BYTES = 16 * 1024
SAMPLE_RATE = 8000  # The same 8 kHz mono 16-bit shape as the silent stream e2e-run.sh writes.


def slow_wav_header():
    data = SLOW_BYTES - 44
    return (b"RIFF" + struct.pack("<I", 36 + data) + b"WAVE"
            + b"fmt " + struct.pack("<IHHIIHH", 16, 1, 1, SAMPLE_RATE, SAMPLE_RATE * 2, 2, 16)
            + b"data" + struct.pack("<I", data))


class Handler(SimpleHTTPRequestHandler):
    def do_GET(self):
        if self.path.split("?", 1)[0] != SLOW_PATH:
            super().do_GET()
            return
        self.send_response(200)
        self.send_header("Content-Type", "audio/wav")
        self.send_header("Content-Length", str(SLOW_BYTES))
        self.end_headers()
        header = slow_wav_header()
        pause = CHUNK_BYTES / SLOW_BYTES_PER_SECOND
        sent = 0
        try:
            while sent < SLOW_BYTES:
                block = header if sent == 0 else b"\x00" * CHUNK_BYTES
                block = block[: min(len(block), SLOW_BYTES - sent)]
                self.wfile.write(block)
                self.wfile.flush()
                sent += len(block)
                time.sleep(pause)
        except (BrokenPipeError, ConnectionResetError):
            pass  # The downloader cancelled mid-stream; the client is gone.

    def do_HEAD(self):
        if self.path.split("?", 1)[0] != SLOW_PATH:
            super().do_HEAD()
            return
        self.send_response(200)
        self.send_header("Content-Type", "audio/wav")
        self.send_header("Content-Length", str(SLOW_BYTES))
        self.end_headers()

    def log_message(self, fmt, *args):
        pass  # e2e-run.sh redirects the server's output; keep the request log out of it.


if __name__ == "__main__":
    port, directory = int(sys.argv[1]), sys.argv[2]
    ThreadingHTTPServer(("127.0.0.1", port), lambda *args: Handler(*args, directory=directory)).serve_forever()