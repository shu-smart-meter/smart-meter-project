# smart-meter-project

Simulation of a smart meter system for recording and managing domestic electricity consumption. This branch is for demonstrating the CI checks made during a pull request.

![CI](https://github.com/shu-smart-meter/smart-meter-project/actions/workflows/ci.yml/badge.svg)

![CodeQL](https://github.com/shu-smart-meter/smart-meter-project/actions/workflows/codeql.yml/badge.svg)

[![Dependabot](https://img.shields.io/badge/Dependabot-security%20alerts-025E8C?logo=dependabot)](https://github.com/shu-smart-meter/smart-meter-project/security/dependabot)

## Requirements

- Windows 10 or 11 with PowerShell
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Optional: Visual Studio or VS Code with the C# Dev Kit extension
- [Docker Desktop for Windows](https://docs.docker.com/desktop/setup/install/windows-install/) with Compose v2 and Linux containers enabled, if you want to run the container

## Getting started

Open PowerShell in the repository root. You can open `SmartMeter.sln` in Visual Studio or VS Code, or use these
commands.

Build the solution:

```powershell
dotnet build .\SmartMeter.sln
```

Run the tests:

```powershell
dotnet test .\SmartMeter.sln
```

Run the server:

```powershell
dotnet run --project .\src\SmartMeter.Server\SmartMeter.Server.csproj
```

The server listens on `http://localhost:5080`. Press `Ctrl+C` to stop it.

Direct runs do not use the Compose defaults. Set the client secret before starting the server if clients need to
request tokens. Set the admin token if you need to call admin-only endpoints:

```powershell
$env:SMART_METER_CLIENT_SECRET = "choose-a-local-secret"
$env:SMART_METER_ADMIN_TOKEN = "choose-a-local-admin-token"
dotnet run --project .\src\SmartMeter.Server\SmartMeter.Server.csproj
```

## Run with Docker

Start Docker Desktop with Linux containers enabled. This project uses a Linux-based .NET image. Check the active
container mode in PowerShell:

```powershell
docker info --format '{{.OSType}}'
```

The command must print `linux`. If it prints `windows`, switch Docker Desktop to Linux containers. Then run this
from the directory that contains `compose.yaml`:

```powershell
docker compose up --build
```

The server is then available on `http://localhost:5080`. Press `Ctrl+C` to stop it. The named volume keeps readings
when you stop or rebuild the container.

### Environment variables

Compose supplies local defaults, so the server can start without a `.env` file. Override these values in PowerShell
or in a `.env` file beside `compose.yaml`:

- `SMART_METER_CLIENT_SECRET` defaults to `local-development-client-secret`. Clients send this value to request a meter token.
- `SMART_METER_ADMIN_TOKEN` defaults to `local-development-admin-token`. Use this bearer token for admin-only endpoints.
- `Billing__UnitPricePerKwh` defaults to `0.24`. This is the price per kWh used to calculate bills.
- `SMART_METER_TOKEN_SECONDS` defaults to `3600`. This sets the lifetime of a meter token in seconds.
- `Storage__Path` is set to `/data/readings.json` inside the Compose named volume. It does not need a host environment variable.

The default credentials are for local development. Set your own values before you expose the server to other people
or networks. A client must use the same `SMART_METER_CLIENT_SECRET` value as the server.

To override values in PowerShell before starting Compose:

```powershell
$env:SMART_METER_CLIENT_SECRET = "choose-a-local-secret"
$env:SMART_METER_ADMIN_TOKEN = "choose-a-local-admin-token"
$env:Billing__UnitPricePerKwh = "0.30"
$env:SMART_METER_TOKEN_SECONDS = "1800"
docker compose up --build
```

These values apply only to the current PowerShell window. To remove an override and use the Compose default, run
`Remove-Item Env:SMART_METER_CLIENT_SECRET` with the matching variable name.

## Running the Smart Meter Clients

The Smart Meter server and clients should be run in seperate PowerShell terminals. The server must be running before the meter clients
are started for it to work.

1. Start the Server

    Open Powershell in the root and move to the server project

    cd .\src\SmartMeter.Server\

    Set the client secret

    $env:SMART_METER_CLIENT_SECRET = "smart-meter-secret"

    Start the server

    dotnet run

    Leave this terminal open while the clients are running. The server listens on http://localhost:5080

2. Start the Clients

    Open Powershell in the root and move to the client project

    cd .\src\SmartMeter.Client\

    Set the same client secret used by the server

    $env:SMART_METER_CLIENT_SECRET = "smart-meter-secret"

    Start the meter clients:

    .\StartMeters.ps1

    This script launches 12 configured Smart Meter clients in seperate PowerShell windows (METER001, METER002, METER003, ..., METER012)

    Each client authenticates with the server, connects to it and begins generating and sending simulated readings

    SMART_METER_CLIENT_SECRET must have the same value in the client and the server PowerShell terminals. You will receieve a 401 Unauthorized response if not

3. Stopping the application

    Use Ctrl+C in the server terminal to stop the server. For the individual clients, you can either use Ctrl+C or close their PowerShell windows.
