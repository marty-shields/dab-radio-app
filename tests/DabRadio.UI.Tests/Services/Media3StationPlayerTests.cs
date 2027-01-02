namespace DabRadio.UI.Tests.Services;

/// <summary>The App can't be referenced from the tests, so the player's retry path and episode resumption are asserted against its source file.</summary>
public class Media3StationPlayerTests
{
    private static string Source => RepoFiles.Read("src", "DabRadio.App", "Services", "Media3StationPlayer.cs");

    // Failures retry through one path: every failure site — a failed resolve, a missing player, a playback
    // error, the stall watchdog — reports to the machine through FailPlayback, which schedules the one retry.
    // No site keeps its own loop re-invoking the machine, or the two retry paths drift apart.
    [Test]
    public void Resolve_failures_retry_through_the_single_path() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Not.Contain("while (true)"),
                "PlayAsync and PlayEpisodeAsync carry no retry loop of their own; a failure retries once through FailPlayback.");
            Assert.That(OccurrencesOf("machine.OnFailure"), Is.EqualTo(1),
                "Only FailPlayback records a failure, so every failure retries the same way.");
            Assert.That(Source, Does.Not.Contain("RetryEpisodeAsync"),
                "The station and episode retries are one method dispatching on the current target.");
            Assert.That(Source, Does.Contain("_ = RetryAsync(retryDelay, token)"),
                "FailPlayback schedules the one retry for whichever target is current.");
        });

    [Test]
    public void Player_unavailable_fails_fast_without_a_loop() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Contain("FailPlayback(\"Player unavailable\")"),
                "A missing player is one failure through the single path, which schedules the retry itself.");
            Assert.That(Source, Does.Not.Contain("resolved = new ReadFailed(\"Player unavailable\")"),
                "The null-player case no longer invents a resolve failure to feed a loop.");
        });

    // An idle player ticks every PositionCacheIntervalMs; raising PositionChanged on every tick would
    // rebuild the UI on values that did not move.
    [Test]
    public void Position_tick_raises_no_event_when_nothing_changed() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Contain("changed = positionMs != cachedPositionMs || durationMs != cachedDurationMs"),
                "The tick compares the freshly read values against the ones already cached.");
            Assert.That(Source, Does.Contain("if (changed)"),
                "PositionChanged fires only when something actually moved.");
            Assert.That(OccurrencesOf("PositionChanged?.Invoke()"), Is.EqualTo(1),
                "The event is raised in exactly one place.");
        });

    // A screen hears a state change only through the player's StateChanged event, and on a device one
    // delivery was lost: the dead-stream retry window closed into Failed, the home screen never saw the
    // event and stayed on Buffering. The position tick re-publishes any state the machine has moved to
    // since the last publication, so a lost delivery recovers within one tick instead of for good.
    [Test]
    public void Position_tick_re_publishes_a_state_the_event_path_may_have_lost() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Contain("if (state != lastPublishedState)"),
                "The tick compares the machine's state against the last published one.");
            Assert.That(OccurrencesOf("lastPublishedState = state;"), Is.EqualTo(1),
                "The tick re-publishes a moved-to state once, marking it published as it re-raises it.");
            Assert.That(OccurrencesOf("StateChanged?.Invoke()"), Is.EqualTo(2),
                "The machine's own event still raises StateChanged, and the tick re-raises a state a lost delivery missed.");
        });

    // The retry window closing into Failed is the terminal state a screen must not miss: on a device the
    // machine's event delivery was lost and the card stayed on Buffering, and the tick's single re-publish
    // per transition was the only other recovery. The terminal path now re-publishes the state itself, and
    // every re-publish — tick and terminal — is logged, so the next device run tells a silent ticker apart
    // from a delivery lost below the event layer.
    [Test]
    public void Terminal_failure_re_publishes_the_state_itself_and_re_publishes_are_logged() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Contain("RepublishState(machine.State)"),
                "FailPlayback's terminal branch re-publishes the Failed state directly, without waiting for a tick.");
            Assert.That(OccurrencesOf("RepublishState("), Is.EqualTo(3),
                "The helper, its definition and the two call sites — the tick and the terminal branch — re-publish through one place.");
            Assert.That(OccurrencesOf("LogStateChangedRepublished"), Is.EqualTo(3),
                "The tick and the terminal branch each log their re-publish, so a device run shows whether it fired.");
        });

    // Failure #11 arms RetryAsync; when the window closes into Failed on #12 that retry is still pending,
    // and on a device it later started a play straight past the closed window — re-buffering overwrote the
    // terminal Failed and the card stuck on Buffering. The terminal branch cancels the retry CTS, so the
    // pending retry's token cancels and no play starts after the window closed.
    [Test]
    public void Terminal_failure_cancels_the_pending_retry()
    {
        var branchStart = Source.IndexOf("The retry window closed into Failed", StringComparison.Ordinal);
        var branchEnd = Source.IndexOf("return;", branchStart, StringComparison.Ordinal);
        var terminalBranch = Source[branchStart..branchEnd];

        Assert.Multiple(() =>
        {
            Assert.That(terminalBranch, Does.Contain("CancelRetry()"),
                "The terminal branch cancels the retry CTS, so a RetryAsync armed by failure #11 cannot start a play after the window closed.");
            Assert.That(terminalBranch, Does.Contain("RepublishState(machine.State)"),
                "The terminal branch still re-publishes the Failed state directly.");
        });
    }

    // The card's play button, the episode list and a session's media-button restore all reach the episode
    // through Play(PodcastEpisode), so the resumption lives here: every entry point starts it at its saved
    // position, on the player's thread-safe seek path.
    [Test]
    public void Episode_play_resumes_at_the_saved_position() =>
        Assert.Multiple(() =>
        {
            Assert.That(Source, Does.Contain("SavedPositionAsync(episode)"),
                "Playback reads the episode's saved position instead of always starting it at 0.");
            Assert.That(Source, Does.Contain("EpisodeProgress.RecordResumePosition(saved)"),
                "The resume rule every playback entry point shares — a watched or missing row keeps no position, so the episode starts at the beginning — lives in EpisodeProgress.");
            Assert.That(Source, Does.Contain("Seek(resumeAt)"),
                "The resume rides the seek path posted to the player's thread.");
        });

    private static int OccurrencesOf(string needle)
    {
        var count = 0;
        var index = Source.IndexOf(needle, StringComparison.Ordinal);
        while (index >= 0)
        {
            count++;
            index = Source.IndexOf(needle, index + needle.Length, StringComparison.Ordinal);
        }

        return count;
    }
}
