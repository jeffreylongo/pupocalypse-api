# pupocalypse-api

Backend for the [pupocalypse.org](https://pupocalypse.org) dog search. It fronts the RescueGroups.org v5 API so the browser never holds a secret, and exposes a small normalized `Dog` model behind `IDogProvider`.

## Local run (no API key)

Development defaults to a mock provider loaded from `Pupocalypse.Api/Fixtures/mock-dogs.json`.

```bash
dotnet run --project Pupocalypse.Api
# GET http://localhost:5190/health
# GET http://localhost:5190/dogs?postalCode=33701
# GET http://localhost:5190/dogs/rg:1001
```

If you use HTTPS launch settings, the ports may be 5xxx; check the console output.

To call RescueGroups locally, set:

```bash
export DogProvider__Name=RescueGroups
export RESCUEGROUPS_API_KEY=your-key
```

If RescueGroups mode starts without a key, the process exits with a clear error. Never commit the key or a `.env` file.

## Endpoints

| Method | Path | Notes |
| --- | --- | --- |
| GET | `/health` | Liveness |
| GET | `/dogs` | Requires `postalCode` (US ZIP or Canadian postal code). Optional: `distance`, `breed`, `age`, `size`, `sex`, `page`, `limit` |
| GET | `/dogs/{id}` | Public ids look like `rg:12345` |

IDs are prefixed with the provider (`rg:`) so later sources can be added without collisions. Every dog includes `organizationName` and `organizationUrl` for RescueGroups attribution.

Responses are cached in memory for 15–60 minutes (default 30). HTTP 429s from RescueGroups are retried with `Retry-After` or exponential backoff.

## CORS

Allowed origins: `https://pupocalypse.org`, `https://www.pupocalypse.org`, `https://jeffreylongo.github.io`, and `localhost` / `127.0.0.1`.

## Tests

```bash
dotnet test
```

Tests and local Development use the mock provider and recorded RescueGroups fixtures. No key is required.

## Render

`render.yaml` describes a **Free** plan web service. Do not create the service until it is approved. After it exists, set `RESCUEGROUPS_API_KEY` in the Render dashboard only.
