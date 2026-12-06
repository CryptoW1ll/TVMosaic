import { useCallback, useEffect, useRef, useState } from 'react';
import { FaCompress, FaExchangeAlt, FaExpand, FaFlag, FaRedo, FaStar, FaThLarge, FaTimes, FaVolumeDown, FaVolumeMute, FaVolumeUp } from 'react-icons/fa';
import { reportChannel } from '../services/channelApi';
import './StreamPlayer.css';

const reportReasons = [
  ['Offline', 'Channel is offline'],
  ['WrongContent', 'Wrong content or channel'],
  ['Duplicate', 'Duplicate channel'],
  ['Inappropriate', 'Inappropriate content'],
  ['Other', 'Other'],
];

function isH264AacLevel(level) {
  const videoCodec = String(level?.videoCodec || '').toLowerCase();
  const audioCodec = String(level?.audioCodec || '').toLowerCase();
  return (videoCodec.startsWith('avc1') || videoCodec.startsWith('avc3'))
    && audioCodec.startsWith('mp4a.40');
}

function getPlaybackError(details) {
  switch (details) {
    case 'manifestLoadError':
      return 'The stream manifest could not be loaded. The channel may be offline or blocking browser access.';
    case 'bufferAppendError':
      return 'This channel sent media the browser could not buffer. Try another channel.';
    case 'manifestIncompatibleCodecsError':
      return 'This channel does not provide a browser-compatible H.264/AAC stream.';
    default:
      return `Stream error: ${details || 'Playback failed'}`;
  }
}

function StreamPlayer({
  channel,
  muted = true,
  onFocus,
  onToggleMute,
  isFavourite = false,
  onToggleFavourite,
  onChangeChannel,
  onChannelReported,
  onClose,
  onExpand,
  compact = false,
  isActive = false,
  showControls = false,
}) {
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState(null);
  const [isFullscreen, setIsFullscreen] = useState(false);
  const [volume, setVolume] = useState(1);
  const [retryKey, setRetryKey] = useState(0);
  const [isReportOpen, setIsReportOpen] = useState(false);
  const [reportReason, setReportReason] = useState(reportReasons[0][0]);
  const [reportDetails, setReportDetails] = useState('');
  const [reportState, setReportState] = useState({ status: 'idle', error: null });
  const videoRef = useRef(null);
  const hlsRef = useRef(null);

  const clearPlayer = useCallback(() => {
    hlsRef.current?.destroy();
    hlsRef.current = null;

    if (videoRef.current) {
      videoRef.current.removeAttribute('src');
      videoRef.current.load();
    }
  }, []);

  useEffect(() => {
    const video = videoRef.current;
    if (!video) return undefined;

    clearPlayer();
    setIsLoading(true);
    setError(null);
    let disposed = false;

    if (!channel?.url) {
      setIsLoading(false);
      setError('Choose a channel to start this screen.');
      return undefined;
    }

    const handleReady = () => {
      setIsLoading(false);
      setError(null);
      video.play().catch(() => undefined);
    };

    const handleNativeError = () => {
      setIsLoading(false);
      setError('The stream could not be played in this browser.');
    };

    const setupPlayback = async () => {
      if (video.canPlayType('application/vnd.apple.mpegurl')) {
        video.src = channel.url;
        video.addEventListener('loadedmetadata', handleReady);
        video.addEventListener('error', handleNativeError);
        video.load();
        return;
      }

      const { default: Hls } = await import('hls.js');
      if (disposed) return;

      if (!Hls.isSupported()) {
        setIsLoading(false);
        setError('HLS playback is not supported in this browser.');
        return;
      }

      const hls = new Hls({
        maxBufferLength: 30,
        maxMaxBufferLength: 60,
        fragLoadRetryDelay: 1000,
        fragLoadRetryMax: 4,
        manifestLoadRetryDelay: 500,
        manifestLoadRetryMax: 2,
      });
      hlsRef.current = hls;
      hls.on(Hls.Events.MANIFEST_LOADED, (_event, data) => {
        const compatibleLevel = data.levels?.findIndex(isH264AacLevel) ?? -1;
        if (compatibleLevel < 0) return;

        hls.startLevel = compatibleLevel;
        hls.loadLevel = compatibleLevel;
      });
      hls.on(Hls.Events.MANIFEST_PARSED, handleReady);
      hls.on(Hls.Events.ERROR, (_event, details) => {
        if (!details.fatal) return;
        setIsLoading(false);
        setError(getPlaybackError(details.details));
      });
      hls.loadSource(channel.url);
      hls.attachMedia(video);
    };

    setupPlayback().catch((setupError) => {
      if (disposed) return;
      setIsLoading(false);
      setError(setupError.message || 'Unable to initialize playback.');
    });

    return () => {
      disposed = true;
      video.removeEventListener('loadedmetadata', handleReady);
      video.removeEventListener('error', handleNativeError);
      clearPlayer();
    };
  }, [channel, clearPlayer, retryKey]);

  useEffect(() => {
    if (!videoRef.current) return;
    videoRef.current.volume = volume;
    videoRef.current.muted = muted || volume === 0;
    if (!muted && volume > 0) videoRef.current.play().catch(() => undefined);
  }, [muted, volume]);

  useEffect(() => {
    const handleFullscreenChange = () => {
      setIsFullscreen(document.fullscreenElement === videoRef.current?.parentElement);
    };
    document.addEventListener('fullscreenchange', handleFullscreenChange);
    return () => document.removeEventListener('fullscreenchange', handleFullscreenChange);
  }, []);

  const toggleFullscreen = async () => {
    const player = videoRef.current?.parentElement;
    if (!player) return;

    try {
      if (document.fullscreenElement) await document.exitFullscreen();
      else await player.requestFullscreen();
    } catch {
      setError('Fullscreen is not available in this browser.');
    }
  };

  const handleFocus = (event) => {
    event.stopPropagation();
    onFocus?.();
  };

  const handleMute = (event) => {
    event.stopPropagation();
    if (muted) onToggleMute?.();
    else if (volume === 0) setVolume(1);
    else onToggleMute?.();
  };

  const handleVolumeChange = (event) => {
    event.stopPropagation();
    setVolume(Number(event.target.value));
  };

  const handleReportSubmit = async (event) => {
    event.preventDefault();
    event.stopPropagation();
    if (!channel?.tvgId) {
      setReportState({ status: 'error', error: 'This channel cannot be reported because it has no TVG ID.' });
      return;
    }

    setReportState({ status: 'submitting', error: null });
    try {
      await reportChannel(channel.tvgId, { reason: reportReason, details: reportDetails });
      setReportState({ status: 'submitted', error: null });
      onChannelReported?.(channel);
    } catch (reportError) {
      setReportState({ status: 'error', error: reportError.message || 'The channel report could not be submitted.' });
    }
  };

  return (
    <div className={`stream-player ${compact ? 'stream-player--compact' : ''} ${isActive ? 'stream-player--active' : ''} ${showControls ? 'stream-player--show-controls' : ''}`} onClick={handleFocus}>
      <video ref={videoRef} className="stream-player__video" playsInline muted={muted} autoPlay={false} aria-label={channel?.name || 'Live channel'} />

      {(isLoading || error) && (
        <div className="stream-player__status">
          {isLoading && <span className="player-spinner" aria-label="Loading" />}
          {error && <p>{error}</p>}
          {error && (
            <div className="stream-player__status-actions">
              {onChangeChannel && <button onClick={(event) => { event.stopPropagation(); onChangeChannel(); }} type="button"><FaExchangeAlt /> Change channel</button>}
              {onChannelReported && <button onClick={(event) => { event.stopPropagation(); setReportState({ status: 'idle', error: null }); setIsReportOpen(true); }} type="button"><FaFlag /> Report channel</button>}
              <button onClick={() => setRetryKey((key) => key + 1)} type="button"><FaRedo /> Try again</button>
            </div>
          )}
        </div>
      )}

      {isReportOpen && (
        <div className="stream-player__report-backdrop" onClick={(event) => event.stopPropagation()}>
          <form className="stream-player__report" onSubmit={handleReportSubmit}>
            <div className="stream-player__report-header">
              <div>
                <span className="eyebrow">Report channel</span>
                <strong>{channel?.name || 'Unknown channel'}</strong>
              </div>
              <button className="player-icon-button" onClick={() => setIsReportOpen(false)} aria-label="Close report form" type="button"><FaTimes /></button>
            </div>
            <label>
              Reason
              <select value={reportReason} onChange={(event) => setReportReason(event.target.value)} disabled={reportState.status === 'submitting'}>
                {reportReasons.map(([value, label]) => <option key={value} value={value}>{label}</option>)}
              </select>
            </label>
            <label>
              Details <span>(optional)</span>
              <textarea value={reportDetails} onChange={(event) => setReportDetails(event.target.value)} maxLength={2_000} rows={3} disabled={reportState.status === 'submitting'} placeholder="Tell us what is wrong" />
            </label>
            {reportState.error && <p className="stream-player__report-error">{reportState.error}</p>}
            <div className="stream-player__report-actions">
              <button className="stream-player__report-cancel" onClick={() => setIsReportOpen(false)} type="button">Cancel</button>
              <button className="stream-player__report-submit" disabled={reportState.status === 'submitting'} type="submit">{reportState.status === 'submitting' ? 'Sending…' : 'Submit report'}</button>
            </div>
          </form>
        </div>
      )}

      <div className="stream-player__topbar">
        <div className="stream-player__title">
          <span className="live-pill">Live</span>
          <strong>{channel?.name || 'Choose a channel'}</strong>
        </div>
        <div className="stream-player__top-actions">
          {onToggleFavourite && <button className={`player-icon-button ${isFavourite ? 'is-favourite' : ''}`} onClick={(event) => { event.stopPropagation(); onToggleFavourite(); }} aria-label={isFavourite ? `Remove ${channel?.name || 'channel'} from My List` : `Add ${channel?.name || 'channel'} to My List`} title={isFavourite ? 'Remove from My List' : 'Add to My List'} type="button"><FaStar /></button>}
          {onChannelReported && <button className="player-icon-button" onClick={(event) => { event.stopPropagation(); setReportState({ status: 'idle', error: null }); setIsReportOpen(true); }} aria-label="Report channel" title="Report channel" type="button"><FaFlag /></button>}
          {onExpand && <button className="player-icon-button" onClick={(event) => { event.stopPropagation(); onExpand(); }} aria-label="Open multi-screen workspace" title="Open screens" type="button"><FaThLarge /></button>}
          {onClose && <button className="player-icon-button" onClick={(event) => { event.stopPropagation(); onClose(); }} aria-label="Close player" title="Close player" type="button"><FaTimes /></button>}
        </div>
      </div>

      <div className="stream-player__controls">
        <span>{channel?.category || 'Live television'}</span>
        <div className="stream-player__actions">
          {onChangeChannel && <button className="player-icon-button" onClick={(event) => { event.stopPropagation(); onChangeChannel(); }} aria-label="Change channel" title="Change channel" type="button"><FaExchangeAlt /></button>}
          <div className="stream-player__volume" onClick={(event) => event.stopPropagation()}>
            <button className="player-icon-button" onClick={handleMute} aria-label={muted || volume === 0 ? 'Unmute' : 'Mute'} title={muted || volume === 0 ? 'Unmute' : 'Mute'} type="button">
              {muted || volume === 0 ? <FaVolumeMute /> : volume < 0.5 ? <FaVolumeDown /> : <FaVolumeUp />}
            </button>
            <input className="stream-player__volume-slider" type="range" min="0" max="1" step="0.05" value={volume} onChange={handleVolumeChange} aria-label={`Volume ${Math.round(volume * 100)} percent`} />
          </div>
          <button className="player-icon-button" onClick={(event) => { event.stopPropagation(); toggleFullscreen(); }} aria-label={isFullscreen ? 'Exit fullscreen' : 'Enter fullscreen'} title={isFullscreen ? 'Exit fullscreen' : 'Fullscreen'} type="button">
            {isFullscreen ? <FaCompress /> : <FaExpand />}
          </button>
        </div>
      </div>
    </div>
  );
}

export default StreamPlayer;
