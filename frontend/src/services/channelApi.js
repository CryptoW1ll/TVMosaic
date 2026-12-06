import { channelsApiUrl } from '../config';

async function request(url, options = {}) {
  const response = await fetch(url, {
    ...options,
    headers: {
      Accept: 'application/json',
      ...options.headers,
    },
  });

  if (!response.ok) {
    const errorData = await response.json().catch(() => null);
    const message = errorData?.message || errorData?.title || `Request failed with status ${response.status}`;
    throw new Error(message);
  }

  if (response.status === 204) return null;
  return response.json();
}

export function fetchAllChannels({ signal } = {}) {
  return request(channelsApiUrl, { signal });
}

export function fetchChannelPreflight({ signal } = {}) {
  return request(`${channelsApiUrl}/preflight`, { signal });
}

export function fetchChannel(id, { signal } = {}) {
  return request(`${channelsApiUrl}/${id}`, { signal });
}

export function reportChannel(tvgId, { reason, details } = {}) {
  return request(`${channelsApiUrl}/report/${encodeURIComponent(tvgId)}`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ reason, details }),
  });
}
