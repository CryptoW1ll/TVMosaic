# Repository Guidelines

## Project Structure & Module Organization

- `frontend/` contains the React 19/Vite client. The homepage and catalogue live in `frontend/src/components/App.jsx`, cards/rows are in `frontend/src/components/`, API calls are in `frontend/src/services/`, shared channel logic is in `frontend/src/utils/`, and styles are in `frontend/src/styles.css` and `frontend/src/player.css`.
- `usapi/` contains the ASP.NET Core 9 API. Controllers are in `usapi/Controllers/`, database models and EF context are in `usapi/models/` and `usapi/data/`, playlist parsing/synchronization is in `usapi/Services/` and `usapi/data/`, options are in `usapi/Options/`, and migrations are in `usapi/Migrations/`.
- `TVMosiac.sln` is the backend solution entry point. The root `index.html` is a legacy/static page; frontend work should normally target `frontend/`. The current UI intentionally has one responsive player; future mosaic support should be added as a separate feature rather than reintroducing grid state into the homepage.

## Build, Test, and Development Commands

Run frontend commands from `frontend/`:

```powershell
npm install                 # install JavaScript dependencies
npm run dev                 # start Vite on http://localhost:5173
npm run lint                # run ESLint
npm run build               # create a production build in frontend/dist/
```

Run backend commands from the repository root:

```powershell
dotnet restore TVMosiac.sln
dotnet build TVMosiac.sln
dotnet tool restore
dotnet ef database update --project .\usapi\usapi.csproj --startup-project .\usapi\usapi.csproj
dotnet run --project usapi/usapi.csproj
```

If your current directory is `usapi/`, use paths relative to that directory:

```powershell
dotnet ef database update --project .\usapi.csproj --startup-project .\usapi.csproj
dotnet run --project .\usapi.csproj
```

The API is configured to listen on `http://localhost:5125`; `/health` is liveness and `/health/ready` checks database readiness. Apply migrations explicitly before running the API. Configure the SQL Server connection string in local configuration before running the API; never commit credentials.

## Coding Style & Naming Conventions

Use two spaces in JavaScript/JSX, semicolons only where the surrounding file uses them, and single quotes in frontend code. Use PascalCase for React components and C# types, camelCase for JavaScript variables/functions, and descriptive component filenames such as `ChannelCard.jsx`. Follow the existing ESLint configuration and keep CSS styles near their related component when practical.

## Testing Guidelines

No automated test project is currently checked in. Treat `npm run lint`, `npm run build`, and `dotnet build TVMosiac.sln --no-restore` as required pre-PR checks. For UI or API changes, manually verify the affected flow locally and include relevant reproduction or verification notes in the PR.

## Commit & Pull Request Guidelines

Recent commits use short, imperative descriptions (for example, `Add player button added` and `Update IPTVPlayer.jsx`). Keep commits focused and explain behavior changes clearly. PRs should include a summary, testing commands/results, configuration or migration notes, and screenshots or a short recording for visible frontend changes. Link related issues when available.

## Security & Configuration Tips

Keep `appsettings.json`, `.env*` files containing secrets, database credentials, and deployment tokens out of Git. Use `VITE_API_URL` to point the frontend at the running API and update CORS origins in the backend only for trusted local or deployed hosts.
