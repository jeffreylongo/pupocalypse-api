# pupocalypse-api

[![CI](https://github.com/jeffreylongo/pupocalypse-api/actions/workflows/ci.yml/badge.svg)](https://github.com/jeffreylongo/pupocalypse-api/actions/workflows/ci.yml)
[![Health Check](https://github.com/jeffreylongo/pupocalypse-api/actions/workflows/health-check.yml/badge.svg)](https://github.com/jeffreylongo/pupocalypse-api/actions/workflows/health-check.yml)

Backend API for [pupocalypse.org](https://pupocalypse.org) — a dog adoption search service. It fronts the RescueGroups.org v5 API so the browser never holds a secret, and exposes a normalized `Dog` model behind `IDogProvider`.

**Live API:** https://pupocalypse-api.onrender.com

## Quick Start

```bash
# Clone and run locally (uses mock data, no API key needed)
git clone https://github.com/jeffreylongo/pupocalypse-api.git
cd pupocalypse-api
dotnet run --project Pupocalypse.Api

# Test the endpoints
curl http://localhost:5190/health
curl "http://localhost:5190/dogs?postalCode=33701"
curl http://localhost:5190/dogs/rg:1001
```

## Local Development

### Without API Key (Mock Provider)

Development defaults to a mock provider that returns fixture data from `Pupocalypse.Api/Fixtures/mock-dogs.json`. No configuration needed:

```bash
dotnet run --project Pupocalypse.Api
```

The API runs at `http://localhost:5190` by default. If using HTTPS launch settings, check the console output for the actual port.

### With RescueGroups API Key

To fetch real data from RescueGroups.org:

```bash
export DogProvider__Name=RescueGroups
export RESCUEGROUPS_API_KEY=your-api-key-here
dotnet run --project Pupocalypse.Api
```

If `RescueGroups` mode starts without a valid key, the process exits with a clear error message. Never commit the key or a `.env` file.

## Docker

### Build

```bash
docker build -t pupocalypse-api .
```

### Run (Mock Provider)

```bash
docker run -p 8080:8080 -e DogProvider__Name=Mock pupocalypse-api
```

### Run (RescueGroups Provider)

```bash
docker run -p 8080:8080 \
  -e DogProvider__Name=RescueGroups \
  -e RESCUEGROUPS_API_KEY=your-api-key-here \
  pupocalypse-api
```

The containerized API binds to `0.0.0.0:$PORT` (defaults to 8080).

## Tests

```bash
# Run all tests
dotnet test

# Run tests with verbose output
dotnet test --verbosity normal

# Run tests in Release configuration
dotnet test --configuration Release
```

Tests use the mock provider and recorded RescueGroups fixtures. No API key is required.

## API Endpoints

### `GET /health`

Liveness check endpoint.

**Response:**
```json
{ "status": "ok" }
```

### `GET /dogs`

Search for adoptable dogs near a location.

**Required Query Parameters:**
| Parameter | Description |
| --- | --- |
| `postalCode` | US ZIP (12345 or 12345-6789) or Canadian postal code |

**Optional Query Parameters:**
| Parameter | Type | Default | Description |
| --- | --- | --- | --- |
| `distance` | int | — | Search radius in miles |
| `breed` | string | — | Filter by breed |
| `age` | string | — | Filter by age: `Baby`, `Young`, `Adult`, `Senior` |
| `size` | string | — | Filter by size: `Small`, `Medium`, `Large`, `Extra Large` |
| `sex` | string | — | Filter by sex: `Male`, `Female` |
| `page` | int | 1 | Page number for pagination |
| `limit` | int | 20 | Results per page |

**Response:**
```json
{
  "items": [
    {
      "id": "rg:1001",
      "provider": "RescueGroups",
      "name": "Luna",
      "breed": "Labrador Retriever",
      "age": "Young",
      "sex": "Female",
      "size": "Large",
      "color": "Black",
      "description": "Luna is a playful young lab who loves fetch.",
      "photos": ["https://cdn.example.com/luna.jpg"],
      "city": "St. Petersburg",
      "state": "FL",
      "postalCode": "33701",
      "organizationName": "Suncoast Paws Rescue",
      "organizationUrl": "https://example.org/suncoast-paws",
      "sourceUrl": "https://www.rescuegroups.org/animal/1001",
      "status": "Available",
      "updatedAt": "2026-11-20T15:00:00Z"
    }
  ],
  "total": 42,
  "page": 1,
  "limit": 20
}
```

### `GET /dogs/{id}`

Get a single dog by ID.

**Path Parameters:**
| Parameter | Description |
| --- | --- |
| `id` | Dog ID with provider prefix (e.g., `rg:12345`) |

**Response:** Returns a single `Dog` object, or `404 Not Found`.

## Dog IDs

IDs are prefixed with the provider (`rg:` for RescueGroups) so additional sources can be added without collisions. Every dog includes `organizationName` and `organizationUrl` for attribution.

## Caching

Responses are cached in memory for 15–60 minutes (configurable via `DogCache__Minutes`, default 30). HTTP 429 responses from RescueGroups are retried with `Retry-After` or exponential backoff.

## CORS

Allowed origins:
- `https://pupocalypse.org`
- `https://www.pupocalypse.org`
- `https://jeffreylongo.github.io`
- `localhost` / `127.0.0.1` (any port, for development)

## Render Deployment

The API is deployed on [Render](https://render.com) as a Docker-based web service.

### Configuration

| Setting | Value |
| --- | --- |
| **Service Type** | Web Service (Docker) |
| **Plan** | Free |
| **Region** | Ohio (US East) |
| **Dockerfile Path** | `./Dockerfile` |
| **Health Check Path** | `/health` |

### Environment Variables

Set these in the Render dashboard (not in `render.yaml` for secrets):

| Variable | Description |
| --- | --- |
| `DogProvider__Name` | `Mock` (default) or `RescueGroups` |
| `RESCUEGROUPS_API_KEY` | Your RescueGroups API key (required if using RescueGroups provider) |
| `DogCache__Minutes` | Cache duration in minutes (default: 30) |
| `ASPNETCORE_ENVIRONMENT` | `Production` |

### Switching from Mock to RescueGroups

1. In the Render dashboard, go to your service's **Environment** tab
2. Add or update:
   - `RESCUEGROUPS_API_KEY` = your API key
   - `DogProvider__Name` = `RescueGroups`
3. Save changes — Render will redeploy automatically

### Free Tier Considerations

The Render Free plan spins down after 15 minutes of inactivity. The first request after spin-down triggers a cold start (30–60 seconds). The scheduled health check workflow keeps the service monitored and documents uptime.

### render.yaml

The `render.yaml` file describes the service configuration. It uses `Mock` provider by default. Never commit secrets to this file.

## CI/CD

### Workflows

| Workflow | Trigger | Purpose |
| --- | --- | --- |
| **CI** | Push to `main`, Pull Requests | Build, test, and verify Docker image |
| **Health Check** | Every 6 hours, manual dispatch | Verify live API endpoints respond correctly |

### Running Health Check Manually

Go to **Actions** → **Health Check** → **Run workflow** to trigger an immediate check. You can optionally increase the timeout for debugging cold start issues.

## Project Structure

```
pupocalypse-api/
├── .github/workflows/     # CI and health check workflows
├── Pupocalypse.Api/       # Main API project
│   ├── Fixtures/          # Mock data and recorded API responses
│   ├── Http/              # HTTP client utilities
│   ├── Models/            # Dog, DogSearchFilters, DogSearchResult
│   ├── Options/           # Configuration options
│   ├── Providers/         # IDogProvider implementations
│   └── Program.cs         # Application entry point
├── Pupocalypse.Api.Tests/ # xUnit integration tests
├── Dockerfile             # Multi-stage Docker build
├── render.yaml            # Render deployment configuration
└── README.md
```

## License

[MIT](LICENSE)
