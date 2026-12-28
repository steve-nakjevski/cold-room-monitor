# Cold Room Monitor

[![Checks](https://github.com/steve-nakjevski/cold-room-monitor/actions/workflows/checks.yml/badge.svg?branch=main)](https://github.com/steve-nakjevski/cold-room-monitor/actions/workflows/checks.yml)

A sample app that watches the temperature in the cold rooms of a food warehouse.
When a room gets too warm, the staff see an alarm, act, and write down what they did.

**[Try the demo](https://steve-nakjevski.github.io/cold-room-monitor/).** It runs only in your
browser, 20 times faster than real time. Open the door in room 4, wait about 40 seconds for the
alarm, and confirm it.

All companies, people, rooms and readings are invented.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/pictures/overview-desktop-dark.png">
  <img src="docs/pictures/overview-desktop-light.png" alt="The overview with 12 cold rooms side by side. A band across the page is the allowed range. Two rooms are in alarm, two are outside their limits, one has no data.">
</picture>

The band is the allowed range of every room. A mark above it is too warm, a mark below it is too
cold.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/pictures/room-dark.png">
  <img src="docs/pictures/room-light.png" alt="The room Fish. A chart of the last 24 hours rises out of the allowed range at the end. The room is at 6.8 degrees, 3.8 above the highest allowed, and in alarm.">
</picture>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/pictures/alarms-dark.png">
  <img src="docs/pictures/alarms-light.png" alt="The list of open alarms. The form of one alarm is open, with a note about what happened and what was done.">
</picture>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/pictures/overview-phone-dark.png">
  <img src="docs/pictures/overview-phone-light.png" width="300" alt="The overview on a phone. The 12 rooms are rows and the allowed range is an upright band.">
</picture>

## Run it

You need Docker.

```
docker compose up
```

The first start builds everything and takes a few minutes. Then open http://localhost:5080 and
log in with one of the demo users:

| Email | Password |
|---|---|
| `maria@example.com` | `ColdRoom-demo-1` |
| `jonas@example.com` | `ColdRoom-demo-1` |

The app, the broker and the database listen on 127.0.0.1 only. Their local passwords are in
[compose.yaml](compose.yaml). The demo users are created only in the Development and Demo
environments. Anywhere else the server refuses to start when it is asked to create them.

`docker compose down -v` removes everything again. After a change in the code, start with
`docker compose up --build`.

### Make a room too warm

A normal run raises no alarm. To see one, start with one room that reads 8 degrees warmer:

```
WARM_ROOM=4 docker compose up
```

In PowerShell that is `$env:WARM_ROOM = 4; docker compose up`.

After 10 minutes room 4 has an alarm. It ends with the first normal reading, when everything
runs without the setting again.

### Stop the broker

```
docker compose stop broker
docker compose start broker
```

After 5 minutes without the broker all rooms show "No data". When it runs again, the readings of
that time arrive, and the charts have no hole.

## How the parts fit

```
12 simulated sensors -> collector -> MQTT broker -> server -> browser
                        SQLite file                 PostgreSQL
```

- **Rules.** Rooms, readings and the alarm rules, without any other package. The rules are in
  [src/ColdRoom.Domain](src/ColdRoom.Domain). The cases they are tested with are in
  [tests/alarm-cases.json](tests/alarm-cases.json).
- **Collector.** It reads the sensors every 10 seconds, keeps the readings in a SQLite file and
  sends them to the broker, oldest first. A reading leaves the file only after the broker accepted
  it, so a broker that is stopped for a while loses nothing. The code is in
  [src/ColdRoom.Collector](src/ColdRoom.Collector).
- **Server.** It takes the readings from the broker, stores each one once in PostgreSQL and
  decides about alarms. It has a login and an API, serves the web app, and tells the open pages
  what changed. A server that is stopped for a while loses nothing either: the broker keeps the
  readings for it. The code is in [src/ColdRoom.Api](src/ColdRoom.Api),
  [src/ColdRoom.Application](src/ColdRoom.Application) and
  [src/ColdRoom.Infrastructure](src/ColdRoom.Infrastructure).
- **Web app.** Four screens: login, all rooms, one room with a chart of its last 24 hours, and
  the alarms, which are confirmed with a note. They follow the server live. When the connection
  is lost, the page says so, and it loads everything again when the connection is back. It works
  on a phone, with a keyboard, in light and dark mode. The code is in [web](web).
- **Demo.** The same screens on a small warehouse in the browser, without a server. The alarm
  rules are written a second time in TypeScript and tested with the same cases. The code is in
  [web/src/demo](web/src/demo).

[docs/PROJECT.md](docs/PROJECT.md) says what I wanted to build.
[docs/decisions/](docs/decisions/) holds the decisions I took on the way.

## API

The web app uses these endpoints:

| Endpoint | Does |
|---|---|
| `GET /api/auth/session` | says who is logged in |
| `POST /api/auth/login`, `POST /api/auth/logout` | starts and ends a session |
| `GET /api/rooms`, `GET /api/rooms/{id}` | rooms with limits, current temperature and state |
| `GET /api/rooms/{id}/readings` | the readings of the last 24 hours, with `?after=<time>` only the ones measured later |
| `GET /api/alarms`, `GET /api/alarms?closed=true` | alarms that need attention, or the closed ones |
| `POST /api/alarms/{id}/confirm` | confirms an alarm with a note |
| `/hubs/live` | tells the open pages which room or alarm changed |

## Development

You need the .NET 11 SDK, Node 26 and Docker. Start the broker and the database, then the server,
the collector and the web app, each in its own terminal:

```
docker compose up -d broker database
dotnet run --project src/ColdRoom.Api
dotnet run --project src/ColdRoom.Collector
```

```
cd web
npm ci
npm start
```

Then open http://localhost:4200. The server listens on http://localhost:5080. When it starts in
development, it creates its tables, the 12 rooms and the demo users.

To make room 4 too warm, start the collector like this:

```
dotnet run --project src/ColdRoom.Collector -- --Collector:WarmRoomId=4
```

The demo runs with `npm start -- --configuration demo` on
http://localhost:4200/cold-room-monitor/.

### Watch the readings arrive

```
docker compose exec broker mosquitto_sub -u server -P server-local -t "coldroom/rooms/+/readings" -v
```

Start the server once before you do this. The collector keeps its readings until somebody is
subscribed at the broker, and it cannot tell this watcher from the server.

## Tests

[GitHub runs all of this](.github/workflows/checks.yml) for every pull request.

The server and the collector. The tests start a Mosquitto broker and a PostgreSQL database in
Docker. They take about four minutes.

```
dotnet build
dotnet test
dotnet format --verify-no-changes
```

The web app and the demo:

```
cd web
npm ci
npm run build
npm run build:demo
npm test
npm run lint
npm run format:check
```

Everything together, in a browser. The tests in [e2e](e2e) build the images, start their own
system on other ports, and remove it afterwards. They need the packages of the web app from the
step before.

```
cd e2e
npm ci
npx playwright install chromium
npm run typecheck
npm run format:check
npm test
```

## The collector as a Windows service

The same program runs as a Windows service. Outside development it takes the broker password
from the environment variable `Collector__Broker__Password`.
