import { FaPlay, FaStar } from 'react-icons/fa';
import {
  getChannelCategory,
  getChannelCountryLabel,
  getChannelInitials,
  getChannelKey,
} from '../utils/channelUtils';

function ChannelCard({ channel, isFavourite, onSelect, onToggleFavourite }) {
  const logo = channel.logo || channel.Logo;

  return (
    <article className="channel-card">
      <button className="channel-card__watch" onClick={() => onSelect(channel)} type="button">
        <div className="channel-card__art">
          {logo ? (
            <img
              src={logo}
              alt=""
              loading="lazy"
              onError={(event) => { event.currentTarget.style.display = 'none'; }}
            />
          ) : (
            <span className="channel-card__fallback">{getChannelInitials(channel)}</span>
          )}
          <span className="channel-card__play" aria-hidden="true"><FaPlay /></span>
        </div>
        <div className="channel-card__copy">
          <strong>{channel.name || 'Untitled channel'}</strong>
          <span>{getChannelCategory(channel)} • {getChannelCountryLabel(channel)}</span>
        </div>
      </button>

      <button
        className={`channel-card__favourite ${isFavourite ? 'is-active' : ''}`}
        onClick={(event) => { event.stopPropagation(); onToggleFavourite(getChannelKey(channel)); }}
        aria-label={isFavourite ? `Remove ${channel.name} from My List` : `Add ${channel.name} to My List`}
        title={isFavourite ? 'Remove from My List' : 'Add to My List'}
        type="button"
      >
        <FaStar />
      </button>
    </article>
  );
}

export default ChannelCard;
