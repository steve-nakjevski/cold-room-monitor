# 0004: Web app

[PROJECT.md](../PROJECT.md) says the web app has four screens: login, overview, room and
alarms. They follow the server live, and they work on a phone, with a keyboard, in light and
dark mode. This record says how I built that. It also closes the two points
[0003](0003-server.md) left for this phase: the size of the chart and the logout.

The app is in `web/`, in Angular. The tests that run the whole system in a browser are in
`e2e/`.

## 1. All data goes through one class

The screens know one abstract class, `Backend`. It has the login, the rooms, the readings, the
alarms, the live connection and the clock. `http-backend.ts` is its only implementation, and
the only file that knows there is a server.

Phase 5 needs the same screens in a browser demo without a server. It adds a second
implementation and a start file of its own, so the real app holds nothing of the demo.

- **Nothing of HTTP shows through.** Answers a screen has to handle are values, like "already
  confirmed" or "no such room". Only two things are errors: nobody is logged in, and the server
  did not answer.
- **The clock is part of it**, because time runs faster in the demo.
- **The state of the connection is part of it**, so a test can cut the connection without a
  server. In the demo it never drops. The demo cuts the line between the collector and the server.

A lint rule refuses `HttpClient` and the SignalR client in every other file. The tests of the
screens run on a small `FakeBackend`, so each screen is tested without a server.

I rejected letting each screen call the API through its own service. The demo would then have
to replace several services, or answer HTTP requests that nobody sends.

## 2. The live connection drops and comes back

**What the user sees.** A bar under the header says "Live connection lost. These numbers may be
old.", with the time of the last update. The numbers stay on the screen. The bar goes away when
the connection is back and the screen has loaded again, not before.

**How it comes back.** One loop, in `live.ts`, waits 1, 2, 5 and then every 10 seconds between
the tries. Before each try it asks the server who is logged in. A login that ran out leads to
the login page, not to a bar that never goes away. SignalR has a reconnect of its own. I did not
use it, because it does not cover the first connect and cannot tell a server that is away from
a login that is over.

**Everything loads again.** The page does not know which messages it missed. So after a
reconnect every screen loads all it shows. While the connection is lost, the screens ask for
nothing.

`live.spec.ts` tests the waits and the reload. The end to end test in the file with the same
name cuts the connection, sends a reading that the page is never told about, and lets the
connection back. The new temperature is on the page, and only the reload can have brought it.

**While it is connected**, a message leads to a reload of the screen, at most one each second.
Twelve rooms that send together cause one reload, not twelve. A change that arrives while a
reload is still running is not forgotten. The screen then loads once more.

## 3. Logout closes the live connection

The app closes the live connection first, then logs out, then shows the login page. When the
server does not answer the logout, the app says so, stays logged in and connects again.

An answer "not logged in" to any request ends the same way: connection closed, login page. This
covers a login that ran out and a logout in another tab.

The end to end test "Logging out closes the live connection and the way back" watches the
connection in the browser. It is closed after the logout, and the back button does not show the
rooms again.

The app keeps nothing in the browser's storage. A lint rule refuses it. The login is only in
the cookie that scripts cannot read.

## 4. The chart takes 8640 readings and draws what the pixels can show

One request brings the readings of 24 hours, about 500 KB, when the room opens. I left the
thinning to the page and not to the server, because only the page knows how wide the chart is.

`chartColumns` goes over the readings once. For each pixel column it keeps the lowest and the
highest temperature, and the line is drawn between the two. That is at most one column for each
pixel, on any screen.

Nothing is averaged. A door that was open for a minute is still the highest value of its column.
An average would make exactly that disappear. A test hides one warm reading among 8640 and
finds it again.

A gap of 5 minutes or more between two readings breaks the line and is shaded, so missing
readings do not look like a steady temperature. It is the same 5 minutes as in the alarm rules.
Under the chart, a sentence gives the lowest and the highest value with their times, and the
gaps. A screen reader gets the same sentence.

While the page is open, it asks only for the readings after the newest one it has. For this the
server got one optional parameter, `after`. After a lost connection the chart loads completely.

I draw the chart as SVG without a chart library. It is one line, one band and two axes. A
library would be more code to load than the rest of the page needs, and I would still have to
thin the readings myself.

## 5. A half written note is never lost to a reload

Somebody may be writing a note when an alarm ends, when another room raises one, or when the
connection drops. The form must not close and the text must not go away.

- The form holds the typed text itself. A reload changes the alarm above it, not the form.
- An alarm that leaves the open list keeps its row there until its form is closed.
- When a reload fails, the old lists stay.
- When somebody else confirms the alarm in the meantime, the form says who it was and that the
  own note is not saved. The text stays and can be copied.
- When the answer to the own confirmation gets lost, the form sees that the saved note is its
  own, and says so.

`alarms-page.spec.ts` tests each of these. That the text stays, also when somebody else was
faster, is tested after a live message and after a reconnect. The end to end test "A note stays
when somebody else confirms the alarm first" does it with two people in two browsers.

The text is lost when the user leaves the page, or when the login runs out.

## 6. A state is never only a colour

Each of the four states has its own word and its own icon. The word is always there, on a phone
too.

| State | Icon | On the band |
|---|---|---|
| Normal | tick in a circle | a dot inside the band |
| Outside limits | arrow through a line, up when too warm, down when too cold | a round mark with the icon, outside the band |
| Alarm | bell | a round mark with the icon, outside the band |
| No data | dashed circle with a slash | the icon in the middle of the band |

An old temperature says nothing about now. So the mark of a room without data does not stand at
the last value.

"No data" means the sensor is quiet. "Live connection lost" means this page cannot hear the
server. They have different words and different places.

A normal room has no state colour, so the rooms that need somebody stand out. The heading says how
many there are. On a wide screen the names stand next to it as links. The rooms themselves always
stay in the order of their numbers.

## 7. The design

One band runs across the page. It is the allowed range, and every room has its mark on it. A mark
above the band is too warm, a mark below it is too cold. The band is in the same place for every
room, although each room has its own limits, so dairy and frozen fish can be compared at a glance.

A mark far outside its limits stops at the edge of its area. The number under it says how far it
really is.

- **Wide and narrow.** From 1100 px the rooms are columns and the band lies across the page. Below
  that they are rows and the band stands upright, with too cold on the left and too warm on the
  right.
- **No scrolling.** On a desk all rooms fit a window of 1366 x 650. The areas above and below the
  band shrink with the window, the texts do not. On a phone of 375 x 812 all twelve rooms fit too.
  Tests check both, also with five rooms in trouble, and that no mark covers a text.
- **The other screens** use the same band. It is the allowed range in the chart of a room, and the
  background of the login.
- **Light and dark** follow the system setting.
- **Contrast.** Every text has at least 4.5 to 1 against what is behind it, which is what WCAG
  2.2 asks for at level AA. A test reads the real colours from each page, in both modes.
- **Phone.** Below 700 px the navigation moves to the bottom. A test checks that no screen scrolls
  sideways at 375 px.
- **Font.** Mona Sans comes with the app. The page asks no other host for anything.

## 8. The end to end tests have their own system

The tests in `e2e/` start their own broker, database and server, on other ports, and remove them
with their data afterwards. They do not touch the data of a system that is running for
development. For this, `compose.yaml` takes the ports from the environment. All of them stay
bound to 127.0.0.1. Since phase 5 the server is the image that `docker compose up` starts, and it
serves the web app too.

No collector runs, except in one test at the end (0005, decision 7). The tests send the readings they need with the collector's login. Five warm
readings, measured over the last 12 minutes, raise an alarm at once, so no test waits 10
minutes.

The tests find everything by its role and its name, as a screen reader does. One goes from the
login to the logout with the keyboard only.

Playwright runs the tests without looking at the types, so `npm run typecheck` does that.

## Packages

| Package | Licence | Why |
|---|---|---|
| Angular, Angular Material and CDK | MIT | named in the specification |
| `rxjs`, `tslib` | Apache 2.0, 0BSD | Angular needs them |
| `@microsoft/signalr` | MIT | the browser side of the live connection |
| `@fontsource-variable/mona-sans` | SIL Open Font License 1.1 | the font files |
| `eslint`, `@eslint/js`, `typescript-eslint`, `angular-eslint` | MIT | lint |
| `vitest`, `jsdom`, `prettier` | MIT | unit tests and format |
| `typescript` | Apache 2.0 | the language |
| `@playwright/test` | Apache 2.0 | end to end tests |
| `@types/node` | MIT | type check of the end to end tests |

## Still not handled

- **A smaller phone, or the bar for a lost connection,** takes room from the list. Then it scrolls.
- **A reading that arrives out of order** is missing from a chart that is already open, until
  the chart loads completely again. The collector sends the oldest first, so this is rare.
- **A connection that dies without a word** is noticed after up to 30 seconds. That is how long
  SignalR waits for a quiet server.
- **The readings are sent uncompressed.** Compressing answers behind a login has a security
  side. Done in phase 5, see [0005](0005-demo-and-finish.md), decision 5.
- **Nobody serves the built app yet.** Done in phase 5, see 0005, decisions 3 and 4.
- **The alarm row for a room without data** has only component tests. The server starts to look
  for quiet rooms after 5 minutes, and the end to end tests do not wait that long.
