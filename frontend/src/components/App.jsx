import { lazy, Suspense, useCallback, useEffect, useMemo, useState } from 'react';
import { FaChevronDown, FaPlay, FaSearch, FaStar } from 'react-icons/fa';
import ChannelRow from './ChannelRow';
import {
  getChannelCategory,
  getChannelCategories,
  getChannelCountry,
  getChannelCountryLabel,
  getChannelInitials,
  getCountryPreferenceRank,
  getChannelKey,
  getRandomChannel,
  getPlayableChannels,
  sortChannelsForDiscovery,
} from '../utils/channelUtils';
import { fetchChannelPreflight } from '../services/channelApi';
import '../styles.css';

const IPTVPlayer = lazy(() => import('./IPTVPlayer'));
const ViewingWorkspace = lazy(() => import('./ViewingWorkspace'));
const favouritesStorageKey = 'tv-mosaic:favourite-channels';
const multiViewStorageKey = 'tv-mosaic:multi-view-state';
const preferredCategoryOrder = ['News', 'Sports', 'Motorsport', 'Business', 'Weather', 'Music', 'Movies', 'Series', 'Entertainment', 'Kids', 'Documentary', 'History', 'Technology', 'Health & Fitness', 'Travel', 'Culture', 'Education', 'Religious', 'Gaming', 'Animals', 'True Crime', 'Warfare', 'General'];

function readFavouriteKeys() {
  try {
    const value = JSON.parse(localStorage.getItem(favouritesStorageKey) || '[]');
    return new Set(Array.isArray(value) ? value : []);
  } catch {
    return new Set();
  }
}

function hasSavedMultiViewState() {
  try {
    const value = JSON.parse(localStorage.getItem(multiViewStorageKey) || 'null');
    return Array.isArray(value?.slots) && value.slots.some((slot) => slot?.channelKey || slot?.url);
  } catch {
    return false;
  }
}

function waitForNextPreflight(signal) {
  return new Promise((resolve, reject) => {
    const timeout = setTimeout(resolve, 1200);
    signal?.addEventListener('abort', () => {
      clearTimeout(timeout);
      reject(new DOMException('The channel preflight was cancelled.', 'AbortError'));
    }, { once: true });
  });
}

function App() {
  const [channels, setChannels] = useState([]);
  const [channelState, setChannelState] = useState({ status: 'loading', error: null });
  const [selectedChannel, setSelectedChannel] = useState(null);
  const [workspaceChannel, setWorkspaceChannel] = useState(null);
  const [activeCategory, setActiveCategory] = useState('All');
  const [activeCountry, setActiveCountry] = useState('All');
  const [searchTerm, setSearchTerm] = useState('');
  const [favouriteKeys, setFavouriteKeys] = useState(readFavouriteKeys);
  const [isScrolled, setIsScrolled] = useState(false);
  const [featuredChannel, setFeaturedChannel] = useState(null);
  const [notice, setNotice] = useState(null);
  const loadChannels = useCallback(async (signal) => {
    setChannelState({ status: 'loading', error: null });

    try {
      let preflight;

      do {
        preflight = await fetchChannelPreflight({ signal });
        const validChannels = Array.isArray(preflight?.channels) ? preflight.channels : [];
        setChannels(validChannels);
        setChannelState({
          status: preflight?.status === 'complete' ? 'ready' : 'preflighting',
          error: null,
          checked: preflight?.checked || 0,
          total: preflight?.total || 0,
          valid: preflight?.valid || validChannels.length,
        });

        if (preflight?.status !== 'complete') await waitForNextPreflight(signal);
      } while (preflight?.status !== 'complete');

      const validChannels = Array.isArray(preflight?.channels) ? preflight.channels : [];
      setFeaturedChannel(getRandomChannel(validChannels));
      if (hasSavedMultiViewState() && validChannels.length) setWorkspaceChannel(validChannels[0]);
    } catch (error) {
      if (error.name === 'AbortError') return;
      setChannelState({ status: 'error', error: error.message || 'The catalogue could not be loaded.' });
    }
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    loadChannels(controller.signal);
    return () => controller.abort();
  }, [loadChannels]);

  useEffect(() => {
    const handleScroll = () => setIsScrolled(window.scrollY > 24);
    window.addEventListener('scroll', handleScroll, { passive: true });
    return () => window.removeEventListener('scroll', handleScroll);
  }, []);

  useEffect(() => {
    localStorage.setItem(favouritesStorageKey, JSON.stringify([...favouriteKeys]));
  }, [favouriteKeys]);

  const playableChannels = useMemo(() => getPlayableChannels(channels), [channels]);
  const discoveryChannels = useMemo(() => sortChannelsForDiscovery(playableChannels), [playableChannels]);
  const categories = useMemo(
    () => [...new Set(discoveryChannels.flatMap(getChannelCategories))].sort((a, b) => a.localeCompare(b)),
    [discoveryChannels],
  );
  const orderedCategories = useMemo(() => {
    return [...categories].sort((left, right) => {
      const leftRank = preferredCategoryOrder.indexOf(left);
      const rightRank = preferredCategoryOrder.indexOf(right);
      return (leftRank < 0 ? preferredCategoryOrder.length : leftRank)
        - (rightRank < 0 ? preferredCategoryOrder.length : rightRank)
        || left.localeCompare(right);
    });
  }, [categories]);
  const countries = useMemo(
    () => [...new Set(playableChannels.map(getChannelCountry))]
      .sort((a, b) => getCountryPreferenceRank(a) - getCountryPreferenceRank(b)
        || getChannelCountryLabel(a).localeCompare(getChannelCountryLabel(b))),
    [playableChannels],
  );

  const filteredChannels = useMemo(() => {
    const normalizedSearch = searchTerm.trim().toLowerCase();
    return discoveryChannels.filter((channel) => {
      const matchesCategory = activeCategory === 'All' || activeCategory === 'My List' || getChannelCategories(channel).includes(activeCategory);
      const matchesCountry = activeCountry === 'All' || getChannelCountry(channel) === activeCountry;
      const matchesFavourite = activeCategory !== 'My List' || favouriteKeys.has(getChannelKey(channel));
      const matchesSearch = !normalizedSearch || [channel.name, ...getChannelCategories(channel), channel.tvgId, getChannelCountryLabel(channel), channel.network, ...(channel.altNames || [])]
        .filter(Boolean)
        .some((value) => value.toLowerCase().includes(normalizedSearch));
      return matchesCategory && matchesCountry && matchesFavourite && matchesSearch;
    });
  }, [activeCategory, activeCountry, discoveryChannels, favouriteKeys, searchTerm]);

  const categoryRows = useMemo(() => {
    if (activeCategory !== 'All' || activeCountry !== 'All' || searchTerm.trim()) return [];
    return orderedCategories.map((category) => ({
      title: category,
      channels: discoveryChannels.filter((channel) => getChannelCategories(channel).includes(category)),
    }));
  }, [activeCategory, activeCountry, discoveryChannels, orderedCategories, searchTerm]);

  const displayedFeaturedChannel = featuredChannel || playableChannels[0];

  const toggleFavourite = (key) => {
    setFavouriteKeys((keys) => {
      const nextKeys = new Set(keys);
      if (nextKeys.has(key)) nextKeys.delete(key);
      else nextKeys.add(key);
      return nextKeys;
    });
  };

  const openPlayer = (channel) => setSelectedChannel(channel);
  const closePlayer = () => setSelectedChannel(null);
  const removeReportedChannel = (reportedChannel) => {
    const reportedKey = getChannelKey(reportedChannel);
    setChannels((currentChannels) => currentChannels.filter((channel) => getChannelKey(channel) !== reportedKey));
    setFeaturedChannel((currentChannel) => currentChannel && getChannelKey(currentChannel) === reportedKey ? null : currentChannel);
    setNotice(`${reportedChannel.name || 'Channel'} was removed from the catalogue.`);
    window.setTimeout(() => setNotice(null), 4_000);
  };
  const handleSingleChannelReported = (reportedChannel) => {
    removeReportedChannel(reportedChannel);
    setSelectedChannel(null);
  };
  const openWorkspace = () => {
    if (!selectedChannel) return;
    setWorkspaceChannel(selectedChannel);
    setSelectedChannel(null);
  };

  const renderContent = () => {
    if (channelState.status === 'loading') return <div className="loading-state">Loading your live catalogue…</div>;

    if (channelState.status === 'preflighting') {
      return (
        <div className="loading-state">
          Checking channel availability… {channelState.checked} of {channelState.total} checked ({channelState.valid} working channels found).
        </div>
      );
    }

    if (channelState.status === 'error') {
      return (
        <div className="empty-state">
          <div>
            <h1>We hit a signal problem.</h1>
            <p>{channelState.error}</p>
            <button className="primary-button" onClick={() => loadChannels()} type="button">Try again</button>
          </div>
        </div>
      );
    }

    if (!playableChannels.length) {
      return (
        <div className="empty-state">
          <div>
            <h1>No channels yet.</h1>
            <p>The backend catalogue is reachable, but it has not returned any playable channels.</p>
          </div>
        </div>
      );
    }

    return (
      <>
        <section className="hero" aria-labelledby="featured-channel-title">
          <div className="hero__content">
            <span className="eyebrow">Featured live channel</span>
            <h1 id="featured-channel-title">{displayedFeaturedChannel?.name || 'Live television, your way.'}</h1>
            <div className="hero__meta">
              <strong>Live</strong>
              <span>•</span>
              <span>{getChannelCategory(displayedFeaturedChannel)}</span>
              <span>•</span>
              <span>{playableChannels.length} channels available</span>
            </div>
            <p className="hero__description">
              Browse the full TV Mosaic catalogue and settle into a live stream in one click. Your channels are grouped by category for fast discovery.
            </p>
            <div className="hero__actions">
              <button className="primary-button" onClick={() => openPlayer(displayedFeaturedChannel)} type="button"><FaPlay /> Watch now</button>
              <button className="secondary-button" onClick={() => { setSearchTerm(''); setActiveCategory('My List'); setActiveCountry('All'); }} type="button"><FaStar /> My List</button>
            </div>
          </div>
          <div className="hero__visual" aria-hidden="true">
            {displayedFeaturedChannel?.logo ? <img src={displayedFeaturedChannel.logo} alt="" /> : <span className="hero__fallback">{getChannelInitials(displayedFeaturedChannel)}</span>}
          </div>
        </section>

        <section className="catalogue" id="catalogue" aria-label="Channel catalogue">
          <div className="catalogue-toolbar">
            <div className="catalogue-toolbar__summary">
              <div>
                <span className="eyebrow">Browse the catalogue</span>
                <p>Choose a category or country to focus your viewing.</p>
              </div>
            </div>
            <div className="catalogue-filters">
              <label className="catalogue-filter">
                <span>Category</span>
                <span className="catalogue-filter__control">
                  <select value={activeCategory} onChange={(event) => { setSearchTerm(''); setActiveCategory(event.target.value); }} aria-label="Filter channels by category">
                    <option value="All">All categories</option>
                    {favouriteKeys.size > 0 && <option value="My List">My List</option>}
                    {orderedCategories.map((category) => <option key={category} value={category}>{category}</option>)}
                  </select>
                  <FaChevronDown aria-hidden="true" />
                </span>
              </label>
              <label className="catalogue-filter">
                <span>Country</span>
                <span className="catalogue-filter__control">
                  <select value={activeCountry} onChange={(event) => setActiveCountry(event.target.value)} aria-label="Filter channels by country">
                    <option value="All">All countries</option>
                    {countries.map((country) => <option key={country} value={country}>{getChannelCountryLabel(country)}</option>)}
                  </select>
                  <FaChevronDown aria-hidden="true" />
                </span>
              </label>
              {(activeCategory !== 'All' || activeCountry !== 'All' || searchTerm) && (
                <button className="clear-filters" onClick={() => { setSearchTerm(''); setActiveCategory('All'); setActiveCountry('All'); }} type="button">Clear filters</button>
              )}
            </div>
          </div>

          {searchTerm || activeCategory !== 'All' || activeCountry !== 'All' ? (
            <ChannelRow title={activeCategory === 'My List' ? 'Saved channels' : activeCountry !== 'All' ? getChannelCountryLabel(activeCountry) : activeCategory} channels={filteredChannels} favouriteKeys={favouriteKeys} onSelect={openPlayer} onToggleFavourite={toggleFavourite} isGrid={activeCategory !== 'All' || activeCountry !== 'All' || Boolean(searchTerm.trim())} />
          ) : (
            categoryRows.map((row) => (
              <ChannelRow
                key={row.title}
                title={row.title}
                channels={row.channels}
                favouriteKeys={favouriteKeys}
                onSelect={openPlayer}
                onToggleFavourite={toggleFavourite}
                onViewAll={() => { setSearchTerm(''); setActiveCategory(row.title); setActiveCountry('All'); }}
              />
            ))
          )}
          {!filteredChannels.length && <div className="empty-state"><div><h1>No matches.</h1><p>Try another title, category, or add channels to My List.</p></div></div>}
        </section>
        <p className="footer-note">TV Mosaic • Live channels are supplied by the connected backend catalogue.</p>
      </>
    );
  };

  return (
    <div className="app-shell">
      <header className={`site-nav ${isScrolled ? 'is-scrolled' : ''}`}>
        <a className="brand" href="#top" aria-label="TV Mosaic home"><span className="brand__mark">●</span><span className="brand__name">TV MOSAIC</span></a>
        <nav className="nav-links" aria-label="Primary navigation">
          <a className="nav-link is-active" href="#top">Home</a>
          <a className="nav-link" href="#catalogue">Live TV</a>
          <button className="nav-link" onClick={() => { setSearchTerm(''); setActiveCategory('My List'); setActiveCountry('All'); }} type="button">My List</button>
        </nav>
        <label className="nav-search">
          <FaSearch aria-hidden="true" />
          <input value={searchTerm} onChange={(event) => setSearchTerm(event.target.value)} placeholder="Search channels" aria-label="Search channels" />
        </label>
      </header>

      <main id="top" className="main-content">{renderContent()}</main>

      {notice && <div className="app-notice" role="status">{notice}</div>}

      {selectedChannel && !workspaceChannel && (
        <Suspense fallback={<div className="player-modal"><div className="loading-state">Loading player…</div></div>}>
          <IPTVPlayer channel={selectedChannel} channels={playableChannels} isFavourite={favouriteKeys.has(getChannelKey(selectedChannel))} onToggleFavourite={() => toggleFavourite(getChannelKey(selectedChannel))} onClose={closePlayer} onChangeChannel={setSelectedChannel} onChannelReported={handleSingleChannelReported} onExpand={openWorkspace} />
        </Suspense>
      )}

      {workspaceChannel && (
        <Suspense fallback={<div className="workspace"><div className="loading-state">Loading workspace…</div></div>}>
          <ViewingWorkspace initialChannel={workspaceChannel} channels={playableChannels} favouriteKeys={favouriteKeys} onToggleFavourite={toggleFavourite} onChannelReported={removeReportedChannel} onClose={() => setWorkspaceChannel(null)} />
        </Suspense>
      )}
    </div>
  );
}

export default App;
