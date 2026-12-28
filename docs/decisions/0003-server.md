# 0003: Server

[PROJECT.md](../PROJECT.md) says the server takes the readings from the broker, stores them in
PostgreSQL, decides about alarms, and offers a login, an API and live updates. This record says
how I built that. It also closes the points [0002](0002-collector.md) left for this phase.

The code is in three projects. `src/ColdRoom.Application` has one handler per use case.
`src/ColdRoom.Infrastructure` has the database. `src/ColdRoom.Api` has the endpoints, the hub,
the receiver for the broker and the loop that looks for quiet rooms.

## 1. One reader with a fixed name and a session that never ends

The server logs in at the broker as `server`, with MQTT 5 and the client id `coldroom-server`
from its settings. It does not ask for a clean start, and it sets the session to never expire.
So the broker keeps every reading that is sent while the server is away, and hands them over
when it returns.

The server subscribes again after every connect, with quality of service 1. A broker that lost
its data then knows the subscription again.

`ReceiverTests` stops the server, sends 500 readings and starts it again. All 500 are stored.
The test fails with a clean start, and with a new client id.

## 2. One reading at a time, in the order the broker sends them

The broker hands out one reading at a time (0002, decision 10). The MQTT client gives my
handler one message and waits until it returns. The handler awaits the save. There is no queue
and no background task in between, so nothing can overtake.

`ReceiverTests` sends 70 readings of one room, warm for 11 minutes and then normal. The result
is one alarm with the exact start and end. The test fails when the messages are handled in
parallel.

## 3. A reading is confirmed only after it is saved

I switched off the automatic confirmation of the MQTT client. The order is fixed:

1. Read the message.
2. Save the reading, the room and its alarms in one transaction.
3. Confirm the message to the broker.
4. Tell the open pages.

When the save fails, nothing is confirmed. The receiver drops the connection, waits 5 seconds
and connects again. The broker then sends the same reading again, and the rest after it.

`ReceiverTests` stops PostgreSQL, sends 3 readings, stops the server, and starts both again.
All 3 are stored. The test fails with automatic confirmation. A second test leaves the server
running and only brings the database back.

A save that keeps failing stops everything behind it. I chose that on purpose. The readings
wait at the broker, and a stop that somebody notices is better than readings that are quietly
gone. The receiver logs one warning when it stops, and one line when it works again.

## 4. A message that can never be saved is logged, confirmed and skipped

Decision 3 has a price. One message that fails every time would hold up all the others for
good. So everything that can never be saved is taken out before the save:

- a message that is not JSON, or misses the room, the time or the temperature
- a room number that differs from the room in the topic
- a room that is not known
- a reading from the future (rule 10)
- a temperature below -100 or above 100

No sensor in a food warehouse reads outside -100 to 100. The column holds one decimal place and
three digits before it, so every value in that range fits.

I went through the other fields to see what else could fail the save every time:

- **Room number.** Any number that is not a room is skipped before the save.
- **Measured time.** Every time the message can hold can be stored, down to year 1. A time far
  ahead is refused by rule 10. A time with an offset is stored as the same moment in UTC.
- **Finer than a microsecond.** PostgreSQL keeps microseconds. I cut the time to microseconds
  before I look for the reading, or the same reading would get a new key every time it comes.
- **Temperature.** The check is on the value as it arrives, so 100.01 is refused. The reading
  then rounds it to one decimal place.

`ReceiverTests` sends each kind of broken message with a good reading after it. The broken one
is logged and does not come again after a restart. The good one is stored.

## 5. A reading is stored once

The key of the readings table is room plus measured time. A reading that comes again has the
same key.

The handler does not wait for the database to refuse it. A reading that is newer than the
room's newest cannot be stored yet, so it is inserted. An older or equal one is looked up
first, and skipped when it is there. A skipped reading changes nothing: not the room, not the
alarms, and no page is told.

The key stays as the net below. `DatabaseTests` shows that the database refuses a second row.
`EndToEndTests` lets the collector send 108 readings a second time, and each one is stored
once.

## 6. One writer at a time

Three things write: recording a reading, the check for quiet rooms, and confirming an alarm.
Each one loads, decides and saves. Two at the same moment would each decide on what the other
is about to change. A reading could end a no data alarm that the check is just starting. Two
people could both confirm one alarm, and the note of the first would be gone.

So all three take one lock in the server, `WriteLock`, for the time from load to save.

- A reading and the check never write at the same time. Whoever comes second waits, and then
  sees what the first one saved.
- When two confirmations of one alarm arrive together, the second waits, finds the alarm
  confirmed and gets 409. The first one is kept as it is.

`CheckSilenceTests`, `ConfirmAlarmTests` and `AlarmsTests` hold the first writer in the middle
of its save and send the second one. They fail without the lock.

I rejected a version number on each row with a retry in every writer, and row locks in SQL.
Both do the same job with more code in three places. There is one server and it is the only
writer, so a lock inside it is enough. The database still has two nets: the key of the
readings, and a unique index that allows one open alarm of each type for a room.

## 7. The check for quiet rooms starts 5 minutes after the server

The server looks for quiet rooms every 10 seconds. The first look comes 5 minutes after it
starts.

After a stop, the readings of that time wait at the broker. A check right at the start would
see 12 rooms without a fresh reading and raise 12 alarms that are wrong a few seconds later.
After 5 minutes the waiting readings are stored. A room that is still quiet then really is.

Such a room still gets its alarm, and nothing is lost by the wait. The start time comes from
the rule, 5 minutes after the room's newest reading, not from the moment of the check.

`SilenceLoopTests` tests both: readings that waited at the broker are stored and no room is
called quiet, and a room that stayed quiet has its alarm 5 minutes after the start, with the
start time from the rule.

A check that fails is logged as an error and runs again 10 seconds later.

## 8. Limits that fit the sensors, and one room that can be made warm

A simulated sensor never moves more than 1.0 from its temperature. Each limit of the 12 seeded
rooms is at least 1.5 away from it. So a normal run raises no alarm.

`SeededLimitsTests` checks the distance, and runs a day of readings from the real simulated
sensors through the real rules. `EndToEndTests` runs 15 minutes through the collector's file,
the broker, the server and the database.

For the demo and the tests, the collector has two settings. `Collector:WarmRoomId` names one
room, and `Collector:WarmBy` says how much warmer it reads, 8.0 by default. It can be set at
the start or while the collector runs. `EndToEndTests` makes room 4 warm: no alarm after 9
minutes 50, one alarm after 10 minutes, still one while it stays warm, and it ends with the
first normal reading.

The end to end tests use the collector's real parts on one clock that the test moves. They
call "collect" and "send" themselves for each 10 seconds. The collector's two loops have
their own tests.

## 9. The database

- **Names.** Tables and columns have the names EF Core gives them. A naming rule would be one
  more thing to read, for no gain here.
- **Migrations** are applied when the server starts. With one server there is nobody to run
  them by hand first.
- **Seeding.** The 12 rooms and the two demo users exist only as seed data. Seeding is a
  setting, `Database:Seed`, and it is on only in the development settings. When it is on
  outside Development and Demo, the server refuses to start, before it touches the database.
  The demo password is public, so this must never run by accident. Seeding adds what is
  missing and changes nothing that is there.
- **Port.** `compose.yaml` opens PostgreSQL on 127.0.0.1:5433, not 5432, so it does not
  collide with a PostgreSQL that is installed on the machine.

## 10. Login

I use ASP.NET Core Identity with users only. There are no roles, because the spec has one kind
of user.

- **Cookie.** The login is a cookie that scripts cannot read (HttpOnly), and that the browser
  sends only from the app's own site (SameSite Strict). Outside Development and Demo it is
  sent over https only.
- **Antiforgery token.** Every POST needs it, login and logout too. The server puts it in the
  cookie `XSRF-TOKEN`, which the web app reads, and expects it back in the header
  `X-XSRF-TOKEN`. The token belongs to the user, so login and logout hand out a new one.
- **Wrong passwords.** Five in a row lock the account for 5 minutes. A wrong email, a wrong
  password and a locked account get the same answer, so nobody learns which emails exist.
- **Not logged in** is answered with 401, never with a redirect to a login page.
- **Everything needs a login unless it is marked open.** Only the session and the login are
  open. `OpenEndpointsTests` walks every endpoint and fails when a new one is open by accident.
  A path that does not exist also answers 401 to somebody who is not logged in.

I left two things as Identity sets them. The cookie ends with the browser session. A login
that is used stays valid for 14 days.

## 11. The API

- **Errors** are problem details. They never carry an exception message.
- **Room state** is one of four. When more than one fits, this order decides: no data, alarm,
  outside limits, normal. A room that never sent a reading shows no data at once.
- **Readings** of a room are those of the last 24 hours, oldest first. They are not thinned,
  so a room has up to 8640. Phase 4 decides whether the chart needs fewer.
- **Alarms** come as two lists, newest first. One has every alarm that has not ended or is not
  confirmed. The other has the closed ones, and stops at the newest 100.
- **Confirming** an alarm answers 404 for an unknown alarm, 400 for a missing or too long note,
  and 409 for an alarm that is already confirmed. The problem names the rule in `code`.

## 12. Live updates only say what changed

The hub sends two messages, `roomChanged` and `alarmChanged`, each with one number. The page
then reads the new state through the API, like any other page does.

I rejected sending the new state in the message. That would be a second shape of the same
data, with its own tests, and a second place that must check who may see it. With a number, a
message that gets lost costs nothing. The next read shows the change.

The pages are told after the change is saved and confirmed to the broker. When telling fails,
it is logged as a warning. It never stops the receiver, the check for quiet rooms or a
confirmation.

The hub needs a login. It has no method a page can call, and it takes no antiforgery token. A
page on another site cannot open the connection as the user, because the login cookie is
SameSite Strict.

## Still not handled

- **A second reader with the server's login.** The broker tells the collector that somebody is
  subscribed, not that the server is. Before the server's first start, a reader that logs in
  as `server` gets the readings, and the server never sees them. It needs the server's
  password. The README says to start the server before watching the broker.
- **A stop of many hours.** If storing the waiting readings takes longer than 5 minutes, the
  rooms get no data alarms. They end with the first fresh reading, but somebody has to confirm
  them.
- **A save that fails every time for a reason I did not think of.** It stops the receiver
  until somebody looks. See decision 3.
- **A second server.** The lock of decision 6 lives in one process. Two servers on one
  database would need the version number I rejected.
- **A wrong email is answered faster than a wrong password.** Somebody who measures the time
  can still learn which emails exist.
- **A live connection stays open after logout**, until the page closes it. Done in phase 4, see
  [0004](0004-web-app.md), decision 3.
- **A restart can log everybody out.** The keys that protect the cookies are kept where
  ASP.NET Core puts them by default. In a container that place is empty after a restart. Done in
  phase 5, see [0005](0005-demo-and-finish.md), decision 6.
- **Rooms and users can only be created by seeding.** The spec has no page for it.
- **Readings are never deleted.** 12 rooms make about 100,000 rows a day.
