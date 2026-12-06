import { useCallback, useEffect, useRef, useState } from 'react';
import { FaChevronLeft, FaChevronRight } from 'react-icons/fa';
import ChannelCard from './ChannelCard';
import { getChannelKey } from '../utils/channelUtils';

function ChannelRow({ title, channels, favouriteKeys, onSelect, onToggleFavourite, onViewAll, isGrid = false }) {
  const scrollerRef = useRef(null);
  const [canScrollLeft, setCanScrollLeft] = useState(false);
  const [canScrollRight, setCanScrollRight] = useState(false);

  const updateScrollState = useCallback(() => {
    const scroller = scrollerRef.current;
    if (!scroller) return;

    setCanScrollLeft(scroller.scrollLeft > 4);
    setCanScrollRight(scroller.scrollLeft + scroller.clientWidth < scroller.scrollWidth - 4);
  }, []);

  useEffect(() => {
    if (isGrid) return undefined;

    const scroller = scrollerRef.current;
    if (!scroller) return undefined;

    updateScrollState();
    scroller.addEventListener('scroll', updateScrollState, { passive: true });
    window.addEventListener('resize', updateScrollState);

    return () => {
      scroller.removeEventListener('scroll', updateScrollState);
      window.removeEventListener('resize', updateScrollState);
    };
  }, [channels.length, isGrid, updateScrollState]);

  if (!channels.length) return null;

  const pan = (direction) => {
    const scroller = scrollerRef.current;
    if (!scroller) return;

    scroller.scrollBy({
      left: direction * Math.max(scroller.clientWidth * 0.78, 260),
      behavior: 'smooth',
    });
  };

  return (
    <section className="channel-row" aria-labelledby={`row-${title.replace(/\W+/g, '-').toLowerCase()}`}>
      <div className="section-heading">
        {onViewAll ? (
          <button className="section-heading__title" onClick={onViewAll} type="button">
            <span id={`row-${title.replace(/\W+/g, '-').toLowerCase()}`}>{title}</span>
          </button>
        ) : <h2 id={`row-${title.replace(/\W+/g, '-').toLowerCase()}`}>{title}</h2>}
        <span>{channels.length} {channels.length === 1 ? 'channel' : 'channels'}</span>
        {onViewAll && <button className="section-heading__view-all" onClick={onViewAll} type="button">View all</button>}
      </div>

      <div className="channel-row__viewport">
        {!isGrid && canScrollLeft && (
          <button className="channel-row__arrow channel-row__arrow--left" onClick={() => pan(-1)} aria-label={`Show previous ${title} channels`} type="button">
            <FaChevronLeft />
          </button>
        )}
        <div className={`channel-row__scroller ${isGrid ? 'channel-row__scroller--grid' : ''}`} ref={scrollerRef}>
          {channels.map((channel) => (
            <ChannelCard
              key={`${getChannelKey(channel)}-${channel.url}`}
              channel={channel}
              isFavourite={favouriteKeys.has(getChannelKey(channel))}
              onSelect={onSelect}
              onToggleFavourite={onToggleFavourite}
            />
          ))}
        </div>
        {!isGrid && canScrollRight && (
          <button className="channel-row__arrow channel-row__arrow--right" onClick={() => pan(1)} aria-label={`Show more ${title} channels`} type="button">
            <FaChevronRight />
          </button>
        )}
      </div>
    </section>
  );
}

export default ChannelRow;
