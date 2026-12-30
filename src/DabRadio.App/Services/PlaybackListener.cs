using AndroidX.Media3.Common;
using AndroidX.Media3.Common.Text;
using DeviceInfo = AndroidX.Media3.Common.DeviceInfo;

namespace DabRadio.App.Services;

/// <summary>
/// ExoPlayer listener forwarding the callbacks the app needs; Media3 fires every callback on the interface,
/// so the rest stay empty.
/// </summary>
sealed class PlaybackListener : Java.Lang.Object, IPlayerListener
{
    private readonly Media3StationPlayer owner;

    public PlaybackListener(Media3StationPlayer owner) => this.owner = owner;

    public void OnPlayerStateChanged(bool playWhenReady, int playbackState) => owner.OnPlaybackStateChanged(playWhenReady, playbackState);

    public void OnPlayerError(PlaybackException? error) => owner.OnPlaybackError(error);

    public void OnAudioAttributesChanged(AudioAttributes? attributes)
    {
    }

    public void OnAudioSessionIdChanged(int audioSessionId)
    {
    }

    public void OnAvailableCommandsChanged(PlayerCommands? commands)
    {
    }

    public void OnCues(CueGroup? cues)
    {
    }

    public void OnDeviceInfoChanged(DeviceInfo? deviceInfo)
    {
    }

    public void OnDeviceVolumeChanged(int volume, bool muted)
    {
    }

    public void OnEvents(IPlayer? player, PlayerEvents? events)
    {
    }

    public void OnIsLoadingChanged(bool isLoading)
    {
    }

    public void OnLoadingChanged(bool isLoading)
    {
    }

    public void OnMaxSeekToPreviousPositionChanged(long maxSeekToPreviousPositionMs)
    {
    }

    public void OnMediaItemTransition(MediaItem? mediaItem, int reason)
    {
    }

    public void OnMediaMetadataChanged(MediaMetadata? metadata)
    {
    }

    public void OnMetadata(Metadata? metadata)
    {
    }

    public void OnPlayWhenReadyChanged(bool playWhenReady, int reason)
    {
    }

    public void OnPlaybackSuppressionReasonChanged(int playbackSuppressionReason)
    {
    }

    public void OnPlayerErrorChanged(PlaybackException? error)
    {
    }

    public void OnPlaylistMetadataChanged(MediaMetadata? metadata)
    {
    }

    public void OnRepeatModeChanged(int repeatMode)
    {
    }

    public void OnSeekBackIncrementChanged(long seekBackIncrementMs)
    {
    }

    public void OnSeekForwardIncrementChanged(long seekForwardIncrementMs)
    {
    }

    public void OnShuffleModeEnabledChanged(bool shuffleModeEnabled)
    {
    }

    public void OnSkipSilenceEnabledChanged(bool skipSilenceEnabled)
    {
    }

    public void OnSurfaceSizeChanged(int width, int height)
    {
    }

    public void OnTimelineChanged(Timeline? timeline, int reason)
    {
    }

    public void OnTrackSelectionParametersChanged(TrackSelectionParameters? parameters)
    {
    }

    public void OnTracksChanged(Tracks? tracks)
    {
    }
}
