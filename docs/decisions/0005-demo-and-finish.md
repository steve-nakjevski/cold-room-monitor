# 0005: Demo and finish

[PROJECT.md](../PROJECT.md) asks for a demo in the browser, a README with pictures, checks on
GitHub and one command that runs everything. This record says how I built that. It also closes
the points [0003](0003-server.md) and [0004](0004-web-app.md) left for this phase.

## 1. The demo is a second backend, not a second app

The demo has the same screens as the real app. Only what is behind the class `Backend` is
different: `web/src/demo/` holds a small warehouse with sensors, a door, a collector and the
memory of a server.

- **Its own start file.** `angular.json` has a build for the demo that starts `src/demo/main.ts`.
  The real app holds no code of the demo, and the demo holds no code that calls a server. A lint
  rule stops `src/app` from importing `src/demo`.
- **The alarm rules exist twice**, in C# and in TypeScript. Both run every case of
  `tests/alarm-cases.json`, so they cannot drift apart without a failing test. I rejected running
  the C# rules in the browser. A visitor would load the .NET runtime for one small class.
- **Time runs 20 times faster.** The 10 minutes before an alarm take 30 seconds. A browser test
  raises an alarm, confirms it with a note and fails when that takes longer than two minutes.
- **"Cut the connection" cuts the line between the collector and the server.** That is what this
  project is about. After 5 minutes in the demo all rooms show no data. After "Connect again" the
  saved readings arrive, and the charts have no hole.
- **Nothing is asked, sent or kept.** A test checks that the demo loads only its own files and
  leaves the browser's storage empty. The login page says that any email and password will do.
- **Addresses with `#`.** GitHub Pages has no fallback page for an address like `/rooms/4`. The
  usual way around it, a copy of the start page as `404.html`, answers with an error status.

## 2. The demo bar takes its height from the band

A bar on every page says that this is a demo and what happens next. It cannot be closed.

The overview still fits a window of 1366 x 650, also with all 12 rooms in alarm. The areas above
and below the band shrink by the height of the bar, the texts keep their size. On a phone the page
scrolls, but room 4 and the two buttons are visible together. Tests check all of this.

## 3. The server serves the web app

The app, the API and the live connection have one address. So the login cookie stays SameSite
Strict, and nothing about the login changes.

I rejected a second container with nginx. It would be one more part to run, and a second place
for headers and forwarding rules.

- **The files of the app are open without a login.** They hold no data.
- **Every address of a page answers with the start page**, so a link to a room works. An address
  the app does not know leads to the overview. An unknown address under `/api` or `/hubs` never
  answers with the start page. It answers 401 without a login and 404 with one, as before.
- **Files with a hash in their name** are kept by the browser for a year. The start page is
  checked every time, so a new version shows up at once.

## 4. Security headers

The server sends them with every answer, errors too.

| Header | Value |
|---|---|
| `Content-Security-Policy` | everything only from this server, inline styles allowed, no frames |
| `X-Content-Type-Options` | `nosniff` |
| `Referrer-Policy` | `no-referrer` |
| `Permissions-Policy` | no camera, no microphone, no location |
| `Cache-Control` for `/api` | `no-store` |

- **Inline styles are allowed**, because Angular adds the styles of its components that way. The
  strict way is a new random number in the start page for each request. That is more code for
  little gain here. The app shows the notes people write as text, never as HTML.
- **Inline scripts are not allowed.** The build of Angular added one to load the styles faster. I
  switched that off.
- **The browser tests fail when something was blocked.** They all run with these headers.
- **HTTPS is not part of this repository.** Outside Development and Demo the cookies need it. A
  real installation puts a proxy with a certificate in front. The header that forces https
  (HSTS) belongs there too.
- **The demo on GitHub Pages has none of these headers**, because Pages cannot set them. It has no
  real login and no real data.

## 5. Only the readings and the files of the app are compressed

24 hours of one room are up to 8640 readings. In a test with invented readings, 591 KB became
about 50 KB.

Compressing an answer behind a login can leak a secret. The attack is called BREACH. It needs an
answer that holds a secret and a text the attacker chose. The size of the compressed answer then
tells how much of the secret the text has guessed.

The readings hold only times and temperatures. There is no secret in them and nothing anybody
typed. All other answers stay uncompressed: the session, the login, the rooms, and the alarms with
their notes. An endpoint has to ask for compression with `AllowCompression()`, so a new one is not
compressed by accident. `CompressionTests` checks both sides.

## 6. One command

`docker compose up` starts the broker, the database, the server and the collector.

- **Two images.** The one for the server also builds the web app. Both programs run as a user
  without administrator rights.
- **The server runs as `Demo`.** It creates the 12 rooms and the two demo users, and works on plain
  http. Every port is bound to 127.0.0.1. `ComposeTests` checks that.
- **Two more volumes.** One holds the readings the collector has not sent yet. The other holds the
  keys that protect the login cookie. So a restart loses no reading and logs nobody out.
- **The keys lie on the volume unencrypted**, and the server logs a warning about it. That is fine
  on one's own machine. A real installation has to encrypt them, for example with a certificate.
- **Port 5080 is the same as in development.** So two servers cannot run side by side by accident
  and take the readings from each other (0003, decision 1).

## 7. The browser tests run what people run

They start the image of the server, not the development server of Angular. So the built app, the
headers and the login are tested together.

One test runs at the end, with the collector. All 12 rooms get readings. Then the broker is away
for 25 seconds, and afterwards no room has a gap in its readings. It runs last because the
collector writes into every room, and the other tests need rooms that stand still.

## 8. A change during the first load is not missed

A message that came after the first load, but before the live connection was ready, was lost. A new
alarm could be missing from the count until the next change.

Now the open page loads once more when the connection is ready for the first time.

## 9. Checks on GitHub

`checks.yml` runs for every pull request and every push to `main`. Three jobs run side by side: the
.NET code, the web app, and the browser tests. A fourth publishes the demo, only from `main` and
only when the other three passed.

- The jobs may only read the repository. Only the fourth may write, and only to Pages.
- No secrets are needed.
- Every action is fixed to a commit and not to a version, because a version can be moved to other
  code later.

## Packages

No new package. The images are the official ones for .NET and Node.

| Action | Licence |
|---|---|
| `checkout`, `setup-dotnet`, `setup-node` | MIT |
| `upload-artifact`, `upload-pages-artifact`, `deploy-pages` | MIT |

## Still not handled

- **The alarm rules have to be changed in two places.** The shared cases show when one was
  forgotten, but only for what the cases cover.
- **The images are not published.** `docker compose up` builds them.
- **Readings are still never deleted**, and rooms and users still come only from seeding.
