# 0001: Alarm rules

The Rules section of [PROJECT.md](../PROJECT.md) says what the alarms do. It leaves some
details open. This record says how I filled them in, and why.

The rules live in `src/ColdRoom.Domain`. The room decides everything: `Room.Record` takes a
reading, `Room.CheckSilence` looks for a room that went quiet. Both get the current time from
the caller. The domain never reads a clock, so the tests never wait.

## 1. Late and out of order are two different things

A **late** reading is newer than everything the room has seen, but it arrives long after it
was measured. This happens when the collector saves readings during an outage and sends them
afterwards. A late reading goes through the rules with its measured time. So a saved batch
can start an alarm and end it again, both in the past. This is rule 8.

An **out of order** reading is older than the room's newest reading, or has the same measured
time. It is stored, and the room does not change: not the current temperature, not the alarms.

I rejected the other option, working out the alarms again from the stored history each time an
old reading shows up. It would change alarms that a person may already have confirmed, and
the record of what happened has to stay as it was.

The price: a warm period that arrives out of order raises no alarm. Decision 2 keeps that
from happening in practice.

## 2. Requirement for the collector (phase 2)

Decision 1 only works if readings arrive in the order they were measured. So the collector
must send saved readings oldest first, and new readings must wait behind them. This is a
requirement for phase 2 and is tested there.

## 3. "Open" means not ended

Rule 4 allows one open alarm of each type per room. An alarm is open until it ends. An alarm
that has ended but still waits for a confirmation is not open, so it does not block a new one.

An alarm is closed when it has ended and a person has confirmed it. A person can confirm an
alarm before it ends. It then stays open until the readings are normal again.

## 4. No data

A room has no data when its newest reading is 5 minutes old or more. A room that never sent
a reading counts from the time it was created.

The alarm ends when a reading arrives that is less than 5 minutes old. Old readings from a
saved batch do not end it. Only a fresh one shows that the room is sending again.

## 5. A gap starts the 10 minutes again (rule 9)

Ten minutes outside the limits should mean ten minutes of readings, not two warm readings
with a long silence between them. When a reading is measured 5 minutes or more after the one
before it, the count starts again at that reading.

An alarm that is already open stays open through a gap. It ends only with a normal reading.
No second alarm starts while it is open.

## 6. Readings from the future are refused (rule 10)

A reading measured more than 1 minute after the time it arrived comes from a wrong clock.
Taking it would move the room's newest reading into the future, and every correct reading
after it would look out of order. So it is refused: the room does not change and the reading
is not stored. One minute exactly is still accepted, to allow for small clock differences.

## 7. When an alarm starts and ends

An alarm starts at the moment its rule became true, not when the server noticed:

- A temperature alarm starts 10 minutes after the first reading outside the limits.
- A no data alarm starts 5 minutes after the newest reading.

A temperature alarm ends at the measured time of the first normal reading. A no data alarm
ends at the arrival time of the fresh reading, because that is when the silence was over.

## 8. One temperature alarm type

Too warm and too cold raise the same type of alarm. A reading exactly on a limit is allowed.

## 9. Confirming

A confirmation keeps who confirmed, when, and a note. The note is required and can be 500
characters at most. An alarm can be confirmed once. A second try is refused and the first
confirmation stays.

## 10. One list of cases for both versions of the rules

The demo in phase 5 has the alarm rules a second time, in TypeScript. To keep both versions
the same, the rules that depend on time are tested from one file, `tests/alarm-cases.json`.
The .NET tests run it now. The TypeScript tests will run the same file.

A case looks like this:

```json
{
  "name": "A gap of 5 minutes between readings starts the 10 minutes again",
  "room": { "lowest": 2.0, "highest": 8.0 },
  "steps": [
    { "at": "00:00", "reading": 9.0 },
    { "at": "04:00", "reading": 9.0 },
    { "at": "09:00", "reading": 9.0 },
    { "at": "13:00", "reading": 9.0 },
    { "at": "17:00", "reading": 9.0 }
  ],
  "expect": { "currentTemperature": 9.0, "alarms": [] }
}
```

- Times are minutes and seconds from the start of the case.
- A step with `reading` is a reading that arrives at `at`. It was measured at `measured`, or
  at `at` when `measured` is left out. With `"refused": true` the reading must be refused.
- A step with `"check": true` looks for silence at `at`.
- `expect` holds the current temperature and all alarms of the room, oldest first. An alarm
  has a `type` (`temperature` or `noData`), `startedAt` and `endedAt`, which is `null` while
  the alarm is open.

## Not handled

A collector clock that runs behind the server. Its readings look older than they are, so a
no data alarm can start too early. A real installation would keep the clocks in step with NTP.
