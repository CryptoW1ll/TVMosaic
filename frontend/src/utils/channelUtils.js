export const excludedChannelIds = new Set([29952]);
export const preferredCountryCodes = ['US', 'GB', 'CA', 'AU', 'NZ', 'IE', 'ZA'];

export function getChannelId(channel) {
  return channel?.channelId ?? channel?.id ?? null;
}

export function isPlayableChannel(channel) {
  return Boolean(channel?.url) && !excludedChannelIds.has(getChannelId(channel));
}

export function getPlayableChannels(channels) {
  return Array.isArray(channels) ? channels.filter(isPlayableChannel) : [];
}

export function getRandomChannel(channels) {
  const playableChannels = getPlayableChannels(channels);
  if (playableChannels.length === 0) return null;

  const preferredChannels = playableChannels.filter((channel) => getCountryPreferenceRank(channel) < preferredCountryCodes.length);
  const pool = preferredChannels.length ? preferredChannels : playableChannels;
  return pool[Math.floor(Math.random() * pool.length)];
}

export function getCountryPreferenceRank(channelOrCode) {
  const code = typeof channelOrCode === 'string' ? channelOrCode : getChannelCountry(channelOrCode);
  const index = preferredCountryCodes.indexOf(code);
  return index >= 0 ? index : preferredCountryCodes.length;
}

export function sortChannelsForDiscovery(channels) {
  return [...channels].sort((left, right) => (
    getCountryPreferenceRank(left) - getCountryPreferenceRank(right)
      || (left.name || '').localeCompare(right.name || '')
  ));
}

export function getChannelKey(channel) {
  return String(getChannelId(channel) ?? channel?.url ?? '');
}

export function getChannelCategory(channel) {
  return getChannelCategories(channel)[0] || 'General';
}

export function getChannelCategories(channel) {
  const sourceCategories = Array.isArray(channel?.categories)
    ? channel.categories
    : Array.isArray(channel?.Categories)
      ? channel.Categories
      : [channel?.category || channel?.Category];
  const categories = sourceCategories.length ? sourceCategories : [channel?.category || channel?.Category];
  return [...new Set(categories.filter(Boolean).map((category) => category.trim()).filter(Boolean))];
}

export function getChannelCountry(channel) {
  const explicitCountry = channel?.country || channel?.tvgCountry || channel?.['tvg-country'];
  if (explicitCountry?.trim()) return explicitCountry.trim().toUpperCase();

  const tvgId = String(channel?.tvgId || '');
  const countryMatch = tvgId.match(/(?:^|[._-])([a-z]{2})(?=@|$)/i);
  return countryMatch?.[1]?.toUpperCase() || 'XX';
}

export function getChannelCountryLabel(channelOrCode) {
  const code = typeof channelOrCode === 'string' ? channelOrCode : getChannelCountry(channelOrCode);
  if (code === 'XX') return 'Unknown country';

  try {
    return new Intl.DisplayNames(['en'], { type: 'region' }).of(code) || code;
  } catch {
    return code;
  }
}

export function getChannelInitials(channel) {
  return (channel?.name || 'TV')
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((word) => word[0])
    .join('')
    .toUpperCase();
}
