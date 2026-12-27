# Cold Room Monitor

A sample app that watches the temperature in the cold rooms of a food warehouse.
When a room gets too warm, the staff see an alarm, act, and write down what they did.

All companies, people, rooms and readings are invented.

- [docs/PROJECT.md](docs/PROJECT.md) says what I am building, and in which phases.
- [docs/decisions/](docs/decisions/) holds the decisions I took on the way.

## Where it stands

Phases 1 and 2 of 5 are done. There is no server, database or web app yet.

1. **Rules.** Rooms, readings and the alarm rules, with unit tests. The rules are in
   [src/ColdRoom.Domain](src/ColdRoom.Domain). The cases they are tested with are in
   [tests/alarm-cases.json](tests/alarm-cases.json).
2. **Collector.** It reads 12 simulated sensors every 10 seconds, keeps the readings in a
   SQLite file and sends them to the broker, oldest first. A reading leaves the file only after
   the broker accepted it, so a broker that is stopped for a while loses nothing. The code is in
   [src/ColdRoom.Collector](src/ColdRoom.Collector).

## Build and test

You need the .NET 11 SDK and Docker. The collector tests start a Mosquitto broker in Docker.

```
dotnet build
dotnet test
dotnet format --verify-no-changes
```

## Run the collector

```
docker compose up -d broker
dotnet run --project src/ColdRoom.Collector
```

The broker listens on 127.0.0.1 only. Its local passwords are in [compose.yaml](compose.yaml).
To watch the readings arrive:

```
docker compose exec broker mosquitto_sub -u server -P server-local -t "coldroom/rooms/+/readings" -v
```

The same program runs as a Windows service. Outside development it takes the broker password
from the environment variable `Collector__Broker__Password`.
