import { useEffect, useState } from 'react';
import { FaTimes } from 'react-icons/fa';
import StreamPlayer from './StreamPlayer';
import ChannelPicker from './ChannelPicker';
import { getChannelKey, getPlayableChannels } from '../utils/channelUtils';
import './ViewingWorkspace.css';

const presets = [1, 2, 4];
const multiViewStorageKey = 'tv-mosaic:multi-view-state';

function readSavedState() {
  try {
    const value = JSON.parse(localStorage.getItem(multiViewStorageKey) || 'null');
    return value && typeof value === 'object' ? value : null;
  } catch {
    return null;
  }
}

function createInitialViewState(initialChannel, channels) {
  const savedState = readSavedState();
  const playableChannels = getPlayableChannels(channels);
  const preset = presets.includes(savedState?.preset) ? savedState.preset : 2;
  const savedSlots = Array.isArray(savedState?.slots) ? savedState.slots : [];
  const resolveChannel = (savedSlot) => playableChannels.find((channel) => (
    (savedSlot?.channelKey && getChannelKey(channel) === String(savedSlot.channelKey))
      || (savedSlot?.url && channel.url === savedSlot.url)
  ));

  return Array.from({ length: preset }, (_, id) => ({
    id,
    channel: resolveChannel(savedSlots.find((slot) => Number(slot.id) === id)) || (id === 0 ? initialChannel : null),
  }));
}

function ViewingWorkspace({ initialChannel, channels, favouriteKeys, onToggleFavourite, onChannelReported, onClose }) {
  const [savedState] = useState(readSavedState);
  const [preset, setPreset] = useState(() => presets.includes(savedState?.preset) ? savedState.preset : 2);
  const [slots, setSlots] = useState(() => createInitialViewState(initialChannel, channels));
  const [activeSlotId, setActiveSlotId] = useState(() => {
    const savedActiveSlotId = Number(savedState?.activeSlotId);
    return Number.isInteger(savedActiveSlotId) && savedActiveSlotId >= 0 && savedActiveSlotId < (presets.includes(savedState?.preset) ? savedState.preset : 2)
      ? savedActiveSlotId
      : 0;
  });
  const [audioEnabled, setAudioEnabled] = useState(() => savedState?.audioEnabled !== false);
  const [pickerSlotId, setPickerSlotId] = useState(null);

  useEffect(() => {
    try {
      localStorage.setItem(multiViewStorageKey, JSON.stringify({
        preset,
        activeSlotId,
        audioEnabled,
        slots: slots.map((slot) => ({
          id: slot.id,
          channelKey: slot.channel ? getChannelKey(slot.channel) : null,
          url: slot.channel?.url || null,
        })),
      }));
    } catch {
      // Local storage may be unavailable in private or restricted browsing modes.
    }
  }, [activeSlotId, audioEnabled, preset, slots]);

  const changePreset = (nextPreset) => {
    setSlots((currentSlots) => {
      const activeChannel = currentSlots.find((slot) => slot.id === activeSlotId)?.channel;
      const nextSlots = Array.from({ length: nextPreset }, (_, id) => currentSlots[id] || ({ id, channel: null }));

      if (activeSlotId >= nextPreset) {
        if (activeChannel) nextSlots[0] = { id: 0, channel: activeChannel };
        setActiveSlotId(0);
      }

      return nextSlots;
    });
    setPreset(nextPreset);
  };

  const focusSlot = (slotId) => {
    setActiveSlotId(slotId);
    setAudioEnabled(true);
  };

  const toggleSlotAudio = (slotId) => {
    if (slotId !== activeSlotId) {
      focusSlot(slotId);
      return;
    }
    setAudioEnabled((enabled) => !enabled);
  };

  const selectChannel = (channel) => {
    setSlots((currentSlots) => currentSlots.map((slot) => (
      slot.id === pickerSlotId ? { ...slot, channel } : slot
    )));
    setActiveSlotId(pickerSlotId);
    setAudioEnabled(true);
    setPickerSlotId(null);
  };

  return (
    <div className="workspace" role="dialog" aria-modal="true" aria-label="Multi-screen viewing workspace">
      <header className="workspace__header">
        <div>
          <span className="eyebrow">Multi-view</span>
        </div>
        <div className="workspace__actions">
          <div className="workspace__presets" aria-label="Screen layout">
            {presets.map((option) => (
              <button
                key={option}
                className={preset === option ? 'is-active' : ''}
                onClick={() => changePreset(option)}
                aria-label={`${option} screen layout`}
                type="button"
              >
                {option}
              </button>
            ))}
          </div>
          <button className="player-icon-button" onClick={onClose} aria-label="Close viewing workspace" title="Close workspace" type="button"><FaTimes /></button>
        </div>
      </header>

      <main className={`workspace__grid workspace__grid--${preset}`}>
        {slots.map((slot) => (
          <section className={`workspace__slot ${activeSlotId === slot.id ? 'is-active' : ''} workspace__slot--show-controls`} key={slot.id} aria-label={`Screen ${slot.id + 1}`}>
            {slot.channel ? (
              <StreamPlayer
                channel={slot.channel}
                muted={activeSlotId !== slot.id || !audioEnabled}
                isActive={activeSlotId === slot.id}
                compact={preset > 1}
                showControls
                isFavourite={favouriteKeys.has(getChannelKey(slot.channel))}
                onToggleFavourite={() => onToggleFavourite(getChannelKey(slot.channel))}
                onFocus={() => focusSlot(slot.id)}
                onToggleMute={() => toggleSlotAudio(slot.id)}
                onChangeChannel={() => setPickerSlotId(slot.id)}
                onChannelReported={(reportedChannel) => {
                  setSlots((currentSlots) => currentSlots.map((currentSlot) => (
                    currentSlot.id === slot.id ? { ...currentSlot, channel: null } : currentSlot
                  )));
                  onChannelReported?.(reportedChannel);
                }}
              />
            ) : (
              <button className="workspace__empty" onClick={() => setPickerSlotId(slot.id)} type="button">
                <span className="workspace__empty-plus">+</span>
                <strong>Choose a channel</strong>
                <span>Screen {slot.id + 1}</span>
              </button>
            )}
          </section>
        ))}
      </main>

      {pickerSlotId !== null && (
        <ChannelPicker
          channels={channels}
          eyebrow={`Screen ${pickerSlotId + 1}`}
          onClose={() => setPickerSlotId(null)}
          onSelect={selectChannel}
        />
      )}
    </div>
  );
}

export default ViewingWorkspace;
