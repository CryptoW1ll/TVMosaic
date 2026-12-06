# TV Mosaic frontend

The frontend is a React 19 application served by Vite. It requests the backend preflight catalogue, presents verified live channels in a Netflix-style catalogue, and opens one responsive live player at a time. The player can expand into a separate 1, 2, or 4-screen viewing workspace with one focused audio stream.

## Local development

Install dependencies and start the development server:

```powershell
npm install
npm run dev
```

The app runs at `http://localhost:5173` and expects the API at `http://localhost:5125`. Set `VITE_API_URL` in a local `.env` file to override the API origin, for example:

```text
VITE_API_URL=http://localhost:5125
```

Useful checks:

```powershell
npm run lint
npm run build
npm run preview
```

## Source layout

- `src/components/App.jsx` owns catalogue state, filtering, favorites, and entry into the player/workspace surfaces.
- `src/components/ChannelCard.jsx` and `src/components/ChannelRow.jsx` render the catalogue rows.
- `src/components/IPTVPlayer.jsx` provides the single-player modal.
- `src/components/StreamPlayer.jsx` is the shared HLS playback surface used by both modes.
- `src/components/ViewingWorkspace.jsx` provides the 1/2/4-screen layouts and per-screen channel picker.
- `src/services/channelApi.js` is the single HTTP boundary for channel operations.
- `src/utils/channelUtils.js` contains channel identity, filtering, and random-selection helpers.
- `src/assets/` and `public/` contain bundled and public static assets.

The frontend does not store database credentials. Keep environment files containing secrets untracked.

The catalogue calls `GET /api/Channel/preflight`; the API checks HTTP(S) stream availability with a short-lived server-side cache and returns only verified channels. The initial response may report progress while checks are running.
