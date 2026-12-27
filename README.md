# Cold Room Monitor

A sample app that watches the temperature in the cold rooms of a food warehouse.
When a room gets too warm, the staff see an alarm, act, and write down what they did.

All companies, people, rooms and readings are invented.

- [docs/PROJECT.md](docs/PROJECT.md) says what I am building, and in which phases.
- [docs/decisions/](docs/decisions/) holds the decisions I took on the way.

## Where it stands

Phases 1 to 4 of 5 are done. The browser demo and one command to start everything come next.

1. **Rules.** Rooms, readings and the alarm rules, with unit tests. The rules are in
   [src/ColdRoom.Domain](src/ColdRoom.Domain). The cases they are tested with are in
   [tests/alarm-cases.json](tests/alarm-cases.json).
2. **Collector.** It reads 12 simulated sensors every 10 seconds, keeps the readings in a
   SQLite file and sends them to the broker, oldest first. A reading leaves the file only after
   the broker accepted it, so a broker that is stopped for a while loses nothing. The code is in
   [src/ColdRoom.Collector](src/ColdRoom.Collector).
3. **Server.** It takes the readings from the broker, stores each one once in PostgreSQL and
   decides about alarms. It has a login, an API for rooms, readings and alarms, and it tells
   the open pages what changed. A server that is stopped for a while loses nothing either: the
   broker keeps the readings for it. The code is in [src/ColdRoom.Api](src/ColdRoom.Api),
   [src/ColdRoom.Application](src/ColdRoom.Application) and
   [src/ColdRoom.Infrastructure](src/ColdRoom.Infrastructure).
4. **Web app.** Four screens: login, all rooms, one room with a chart of its last 24 hours, and
   the alarms, which are confirmed with a note. They follow the server live. When the connection
   is lost, the page says so, and it loads everything again when the connection is back. It works
   on a phone, with a keyboard, in light and dark mode. The code is in [web](web). The tests that
   run everything together in a browser are in [e2e](e2e).

## Build and test

You need the .NET 11 SDK, Node 26 and Docker.

The server and the collector. The tests start a Mosquitto broker and a PostgreSQL database in
Docker. They take about four minutes.

```
dotnet build
dotnet test
dotnet format --verify-no-changes
```

The web app:

```
cd web
npm ci
npm run build
npm test
npm run lint
npm run format:check
```

Everything together, in a browser. The tests start their own broker, database, server and web
app on other ports, and remove them afterwards. They need the packages of the web app from the
step before.

```
cd e2e
npm ci
npx playwright install chromium
npm run typecheck
npm run format:check
npm test
```

## Run it

Start the broker and the database, then the server, the collector and the web app, each in its
own terminal:

```
docker compose up -d
dotnet run --project src/ColdRoom.Api
dotnet run --project src/ColdRoom.Collector
```

```
cd web
npm ci
npm start
```

Then open http://localhost:4200 and log in with one of the demo users below.

The broker and the database listen on 127.0.0.1 only. Their local passwords are in
[compose.yaml](compose.yaml).

The server listens on http://localhost:5080. When it starts in development, it creates its
tables, the 12 rooms and two demo users:

| Email | Password |
|---|---|
| `maria@example.com` | `ColdRoom-demo-1` |
| `jonas@example.com` | `ColdRoom-demo-1` |

The demo users are created only in the Development and Demo environments. Anywhere else the
server refuses to start when it is asked to create them.

The web app uses this API:

| Endpoint | Does |
|---|---|
| `GET /api/auth/session` | says who is logged in |
| `POST /api/auth/login`, `POST /api/auth/logout` | starts and ends a session |
| `GET /api/rooms`, `GET /api/rooms/{id}` | rooms with limits, current temperature and state |
| `GET /api/rooms/{id}/readings` | the readings of the last 24 hours, with `?after=<time>` only the ones measured later |
| `GET /api/alarms`, `GET /api/alarms?closed=true` | alarms that need attention, or the closed ones |
| `POST /api/alarms/{id}/confirm` | confirms an alarm with a note |
| `/hubs/live` | tells the open pages which room or alarm changed |

### Make a room too warm

A normal run raises no alarm. To see one, start the collector with one room that reads 8
degrees warmer:

```
dotnet run --project src/ColdRoom.Collector -- --Collector:WarmRoomId=4
```

After 10 minutes room 4 has an alarm. It ends with the first normal reading, when the
collector runs without the setting again.

### Watch the readings arrive

```
docker compose exec broker mosquitto_sub -u server -P server-local -t "coldroom/rooms/+/readings" -v
```

Start the server once before you do this. The collector keeps its readings until somebody is
subscribed at the broker, and it cannot tell this watcher from the server.

### The collector as a Windows service

The same program runs as a Windows service. Outside development it takes the broker password
from the environment variable `Collector__Broker__Password`.
