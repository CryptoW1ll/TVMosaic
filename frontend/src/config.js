const defaultApiOrigin = 'http://localhost:5125';

export const apiOrigin = (import.meta.env.VITE_API_URL || defaultApiOrigin).replace(/\/$/, '');
export const channelsApiUrl = `${apiOrigin}/api/Channel`;
