# 0002: Collector

[PROJECT.md](../PROJECT.md) says the collector reads each sensor every 10 seconds, saves every
reading to a local SQLite file first and removes it only after the broker confirms it. This
record says how I built that, and what it means for the broker and for the server in phase 3.

The code is in `src/ColdRoom.Collector`. Two loops run next to each other. `CollectLoop` reads
the sensors and saves the readings. `SendLoop` sends what is saved. They share nothing but the
file, so a broker that is away never slows down the reading of the sensors.

## 1. Every reading goes through the file

There is one way to the broker, and it leads through the file. The collect loop never sends.
The send loop never reads a sensor.

I rejected the shorter way, sending a new reading straight away and saving it only when that
fails. It needs two paths, and after an outage the new readings would overtake the saved ones.
[Decision 2 of the alarm rules](0001-alarm-rules.md) forbids exactly that.

## 2. Oldest first, one at a time

The sender takes the 100 oldest readings from the file, sorted by measured time and then by
room. It sends one, waits for the broker's answer, and only then sends the next. At the first
reading the broker does not take, it stops. The loop tries again 5 seconds later, with the
same reading.

A new reading is just one more row in the file. It has the newest time, so it is sent after
everything that was saved before it. No code decides this. The sort order does.

`SendOrderTests` and `BrokerOutageTests` test it against a real Mosquitto: readings saved in
mixed order arrive sorted, a reading saved while 250 others wait arrives last, and 360 readings
collected while the broker was stopped arrive once and in order, together with the round that
was collected while they were going out.

## 3. A reading leaves the file only when the broker accepted it

The collector speaks MQTT 5 and sends with quality of service 1, so the broker answers every
reading. The sender removes a reading only when that answer carries a success code.

It has to be MQTT 5. The broker refuses a reading the login may not send. With MQTT 3.1.1 its
answer looks the same as for an accepted reading, and the collector would delete a reading
nobody got. `ReadingSenderTests` has a test for this, and it fails when I change the protocol
to 3.1.1.

One success code is not enough. When nobody is subscribed, Mosquitto answers "no matching
subscribers". MQTT counts that as success, but the broker has thrown the reading away. So the
sender removes a reading only on the plain "success" code. On "no matching subscribers" it
keeps the reading, stops, and tries again 5 seconds later, like with any other refusal.

I changed this in phase 3. Before that, readings sent before the server had ever subscribed
were lost.

## 4. A reading can arrive twice, never out of order

Accepted readings are removed from the file after their batch, in one transaction. When the
collector stops in the middle of a batch, it sends up to 100 readings again after it starts.
They arrive a second time, in the same order. Rule 7 says the server stores a reading once, so
this costs nothing.

Removing each reading right after its answer would make the repeat smaller, for one more
write to the file per reading. I did not think that was worth it.

## 5. The file is the only queue

The MQTT client keeps nothing for later. It starts with a clean session and has no queue of
its own. A reading is either in the file or accepted by the broker. With a second queue inside
the client I could not say where a reading is after a crash.

## 6. Plain SQLite, without EF Core

The file has one table and four statements. I use `Microsoft.Data.Sqlite` directly. The key is
measured time plus room, so saving the same reading twice keeps one row. Times are stored as
UTC text of a fixed width. Sorting the text sorts by time.

A relative path to the file counts from the program's folder. A Windows service starts in the
system folder, and the file must not end up there.

## 7. Whole seconds, one decimal place

All readings of one round get the same measured time, cut to the whole second. The time is
part of the key on both sides, and whole seconds read the same in the file, in the message and
in the database. Temperatures are rounded to one decimal place before they are saved.

A sensor that fails is logged and skipped for that round. The other rooms are still read.
If it keeps failing, the server raises "no data" for that room after 5 minutes.

## 8. Two logins for the broker

The broker has two users. `collector` may only send readings. `server` may only read them. An
access list holds these two lines, and `BrokerAccessTests` tests each of them, and that a
client without the right password does not get in.

Mosquitto accepts a subscription from `collector` and then delivers nothing to it. So the test
looks at what arrives, not at the answer to the subscription.

No password file is in the repository. `broker/start.sh` writes it from two environment
variables when the container starts. `compose.yaml` sets local passwords. They open nothing
but a broker that listens on this machine.

## 9. No TLS

The broker's port is bound to 127.0.0.1, so the collector and the broker talk on one machine
and nothing crosses a network. A collector on another machine needs TLS, or the password and
the readings travel as plain text. That is not built.

## 10. The broker keeps readings while the server is away

Three settings in `broker/mosquitto.conf`:

- `persistence true`, with a volume in `compose.yaml`. Readings that wait for the server
  survive a restart of the broker.
- `max_queued_messages 200000`. The default is 1000, which is 14 minutes of readings from 12
  rooms. 200000 is about 46 hours.
- `max_inflight_messages 1`. The broker hands one reading at a time to each client, so the
  order stays the one the collector sent.

`BrokerOutageTests` tests it: a reader with a session that does not expire disconnects, the
collector sends 2000 readings, the broker restarts, the reader comes back and gets all 2000 in
measured order. The test fails without the first setting, and without the second.

## What phase 3 must do

Phase 3 is done. [0003](0003-server.md) says how the server does each of these.

- **The server uses a fixed client id and a session that does not expire.** The broker keeps
  readings only for a session it knows. With a new client id, or a clean start, the server gets
  nothing that was sent while it was away.
- **Readings sent before the server has ever subscribed were lost.** The broker has no session
  to keep them for and answers "no matching subscribers". Phase 3 closed this: the collector
  keeps a reading when it gets this answer. See decision 3.
- **The server subscribes with quality of service 1** and stores a reading once, because of
  decision 4.
- **Order from the broker to the server** is the server's job. The broker delivers in order.
  The server must also handle the readings in that order.

## Still not handled

- **The file has no size limit.** 12 rooms make about 100,000 rows a day. A collector that is
  cut off for weeks fills the disk.
- **A full or broken disk stops the collector.** A storage error ends the service. Windows can
  be told to start it again, but nothing more is done.
- **A clock that is set back.** Readings measured after that sort before the ones already
  saved. The server treats them as out of order.
- **A broker that crashes.** Mosquitto writes its waiting readings to disk when it stops and
  every 30 minutes. If it is killed in between, the readings it accepted since then are gone.
- **More than 200000 waiting readings.** After about 46 hours without the server the broker
  drops new ones.
