# Cold Room Monitor

A sample app that watches the temperature in the cold rooms of a food warehouse.
When a room gets too warm, the staff see an alarm, act, and write down what they did.

All companies, people, rooms and readings are invented.

## Why

Food in a warm room has to be thrown away. Someone needs to know quickly, and needs a record
of what happened and what was done about it.

It also shows device work: reading sensors, sending data over an unreliable connection,
and showing it live.

## The parts

```
12 simulated sensors -> collector (Windows service) -> MQTT broker -> server -> browser
                          keeps readings on disk                    PostgreSQL
                          while the connection is down
```

- **Collector.** A .NET worker service that can run as a Windows service. It reads each sensor
  every 10 seconds. Every reading is saved to a local SQLite file first and removed only after
  the broker confirms it.
- **Broker.** Mosquitto in Docker.
- **Server.** ASP.NET Core. It receives readings, stores them, decides about alarms
  and pushes changes to open browsers with SignalR.
- **Web app.** Angular.

Sensors are behind one interface in the collector, so a real sensor could replace the
simulated one without touching anything else.

## Rules

1. Each room has a lowest and a highest allowed temperature.
2. An alarm starts when a room stays outside its limits for 10 minutes. A door that is open
   for a short time raises no alarm.
3. A second alarm type, "no data", starts when a room sends nothing for 5 minutes.
4. A room has at most one open alarm of each type.
5. An alarm ends by itself when the readings are normal again. It stays on the list until
   a person has also confirmed it and written what they did.
6. A reading keeps the time it was measured, not the time it arrived.
7. A reading that arrives twice is stored once.
8. Late readings are stored and can record an alarm that already ended. They never move a
   room's "current temperature" back to an older value.
9. A gap of 5 minutes or more between two readings starts the 10 minutes again. An alarm
   that is already open stays open.
10. A reading measured more than 1 minute after the time it arrived is refused. It does not
    change the current temperature and raises no alarm.

## Screens

- **Overview:** all rooms with their current temperature and state.
- **Room:** a chart of the last 24 hours with the limits drawn on it.
- **Alarms:** open and past alarms, confirm with a note.
- **Login.** One kind of user: warehouse staff.

Every screen works on a phone, in light and dark mode.

## Browser demo

Static files on GitHub Pages with no server. The sensors and alarm rules are simulated in the
browser. Time runs faster than real time, and two buttons let a visitor try the app:
"Open the door in room 4" and "Cut the connection".

The demo's alarm rules are written a second time, in TypeScript. Both versions are tested
against one shared list of cases, so they cannot drift apart unnoticed.

## Stack

.NET 11, ASP.NET Core, EF Core 11, PostgreSQL 18, Angular 22 with Angular Material,
MQTTnet, SQLite, SignalR, Mosquitto, xUnit v3, Testcontainers, Vitest, Playwright,
Docker Compose, GitHub Actions.

Packages added directly must have an MIT, Apache 2.0, BSD or PostgreSQL licence.

## Approaches considered

| Way | Good | Bad |
|---|---|---|
| Collector sends to an MQTT broker (chosen) | The usual standard for sensors | One more part to run |
| Collector sends web requests to the server | Simpler | Looks like any other web app |

## Not included

Real hardware, several warehouses or companies, user management, email or SMS,
a mobile app, microservices.

## Phases

One pull request each.

1. **Rules.** Solution layout, rooms, readings and alarm rules with unit tests.
2. **Collector.** Simulated sensors, local storage, sending to the broker, recovery after an outage.
3. **Server.** Receiving, storing, alarms, login, API and live updates, tested against a real
   database and broker.
4. **Web app.** The four screens.
5. **Demo and finish.** Browser demo, README with pictures, CI, one command to run everything.

## Done when

- `docker compose up` starts everything, and readings appear on the overview.
- Stopping the broker for a few minutes and starting it again loses no reading.
- A room kept warm for 10 minutes raises exactly one alarm.
- The browser demo works on a phone.
