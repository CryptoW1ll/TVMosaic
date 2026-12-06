import { useEffect, useState } from 'react';
import StreamPlayer from './StreamPlayer';
import ChannelPicker from './ChannelPicker';
import '../player.css';

const channelPickerSearchStorageKey = 'tv-mosaic:channel-picker-search';

function readChannelPickerSearch() {
  try {
    return localStorage.getItem(channelPickerSearchStorageKey) || '';
  } catch {
    return '';
  }
}

function IPTVPlayer({ channel, channels, isFavourite, onToggleFavourite, onClose, onExpand, onChangeChannel, onChannelReported }) {
  const [isMuted, setIsMuted] = useState(false);
  const [isPickerOpen, setIsPickerOpen] = useState(false);
  const [pickerSearch, setPickerSearch] = useState(readChannelPickerSearch);

  useEffect(() => {
    try {
      localStorage.setItem(channelPickerSearchStorageKey, pickerSearch);
    } catch {
      // Local storage may be unavailable in private or restricted browsing modes.
    }
  }, [pickerSearch]);

  const handleModalClick = (event) => {
    if (event.target === event.currentTarget) onClose();
  };

  return (
    <div className="player-modal" role="dialog" aria-modal="true" aria-label={`${channel?.name || 'Channel'} player`} onClick={handleModalClick}>
      <div className="player-modal__content" onClick={(event) => event.stopPropagation()}>
        <div className="player-shell">
          <StreamPlayer
            channel={channel}
            muted={isMuted}
            isActive
            onToggleMute={() => setIsMuted((muted) => !muted)}
            isFavourite={isFavourite}
            onToggleFavourite={onToggleFavourite}
            onChangeChannel={() => setIsPickerOpen(true)}
            onChannelReported={onChannelReported}
            onClose={onClose}
            onExpand={onExpand}
          />
        </div>
        <div className="player-modal__details">
          <div>
            <span className="eyebrow">Now streaming</span>
            <h2>{channel?.name || 'Unknown channel'}</h2>
          </div>
          <p>{channel?.category || 'Live television'}</p>
        </div>
      </div>
      {isPickerOpen && (
        <ChannelPicker
          channels={channels}
          eyebrow="Single-screen player"
          title="Change channel"
          onClose={() => setIsPickerOpen(false)}
          searchValue={pickerSearch}
          onSearchChange={setPickerSearch}
          onSelect={(nextChannel) => { onChangeChannel(nextChannel); setIsPickerOpen(false); }}
        />
      )}
    </div>
  );
}

export default IPTVPlayer;
