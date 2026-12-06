import { useMemo, useState } from 'react';
import { FaSearch, FaTimes } from 'react-icons/fa';
import {
  getChannelCategory,
  getChannelCategories,
  getChannelCountryLabel,
  getChannelInitials,
  getChannelKey,
  getPlayableChannels,
} from '../utils/channelUtils';
import './ChannelPicker.css';

const channelPickerSearchStorageKey = 'tv-mosaic:channel-picker-search';

function readChannelPickerSearch() {
  try {
    return localStorage.getItem(channelPickerSearchStorageKey) || '';
  } catch {
    return '';
  }
}

function saveChannelPickerSearch(search) {
  try {
    localStorage.setItem(channelPickerSearchStorageKey, search);
  } catch {
    // Local storage may be unavailable in private or restricted browsing modes.
  }
}

function ChannelPicker({ channels, eyebrow = 'Change channel', title = 'Choose a channel', onClose, onSelect, searchValue, onSearchChange }) {
  const playableChannels = useMemo(() => getPlayableChannels(channels), [channels]);
  const [internalSearch, setInternalSearch] = useState(readChannelPickerSearch);
  const isControlled = typeof onSearchChange === 'function';
  const search = isControlled ? searchValue : internalSearch;
  const query = search.trim().toLowerCase();
  const filteredChannels = playableChannels.filter((channel) => !query || [channel.name, ...getChannelCategories(channel), channel.tvgId, getChannelCountryLabel(channel), channel.network]
    .filter(Boolean)
    .some((value) => value.toLowerCase().includes(query)));
  const updateSearch = (nextSearch) => {
    if (isControlled) onSearchChange(nextSearch);
    else setInternalSearch(nextSearch);
    saveChannelPickerSearch(nextSearch);
  };

  return (
    <div className="channel-picker__backdrop" onClick={onClose}>
      <aside className="channel-picker" onClick={(event) => event.stopPropagation()}>
        <div className="channel-picker__header">
          <div>
            <span className="eyebrow">{eyebrow}</span>
            <h2>{title}</h2>
          </div>
          <button className="player-icon-button" onClick={onClose} aria-label="Close channel picker" type="button"><FaTimes /></button>
        </div>
        <label className="channel-picker__search">
          <FaSearch aria-hidden="true" />
          <input autoFocus value={search} onChange={(event) => updateSearch(event.target.value)} placeholder="Search channels" aria-label="Search channels" />
        </label>
        <div className="channel-picker__list">
          {filteredChannels.map((channel) => (
            <button className="channel-picker__option" key={`${getChannelKey(channel)}-${channel.url}`} onClick={() => onSelect(channel)} type="button">
              {channel.logo ? <img src={channel.logo} alt="" /> : <span>{getChannelInitials(channel)}</span>}
              <div>
                <strong>{channel.name}</strong>
                <small>{getChannelCategory(channel)} • {getChannelCountryLabel(channel)}</small>
              </div>
            </button>
          ))}
          {!filteredChannels.length && <p className="channel-picker__empty">No channels match your search.</p>}
        </div>
      </aside>
    </div>
  );
}

export default ChannelPicker;
