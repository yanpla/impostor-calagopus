# impostor-calagopus

Impostor (Among Us) server administration inside the [Calagopus](https://calagopus.com) panel —
live lobbies, connected players, kicks, IP bans and chat broadcasts, using the panel's own login
and permission system. No second website, no second password.

This is a reimagining of [HayashiUme's Impostor Admin Panel](https://github.com/HayashiUme/Impostor)
as a first-class panel extension rather than a standalone web UI bolted onto the game server.

## Why two pieces

A stock Impostor server has no administrative API — the list of lobbies, who's in them, and the ban
list only exist inside the server process. So this repo ships both halves:

| Piece | What it is | Where it runs |
| ----- | ---------- | ------------- |
| `plugin/` | `Impostor.Plugins.CalagopusAdmin`, a C# Impostor plugin | inside the game server container |
| `extension/` | `dev.yanpla.impostor`, a Calagopus extension (Rust backend + React frontend) | inside the panel |

```
   Browser                    Panel                        Node             Container
┌────────────┐        ┌────────────────────┐         ┌──────────┐      ┌──────────────┐
│ Impostor   │  panel │ React page         │         │          │      │ Impostor     │
│ server tab ├───────►│ /api/client/       │         │  Wings   │      │  + Calagopus │
│            │ session│   servers/{id}/    │  query  │          │      │    Admin     │
│            │        │   impostor/*       ├────────►│  tunnel  ├─────►│  :22042      │
└────────────┘        │ (permission-gated) │  (TCP)  │          │      │  (bearer)    │
                      └────────────────────┘         └──────────┘      └──────────────┘
```

The panel's Rust backend reaches the plugin over a **Wings query tunnel** — Wings opens a TCP
socket to the container from the node's side and proxies the bytes back over a WebSocket. Two
consequences worth knowing:

- **The admin port is never exposed to the internet.** It does not need to be an allocation. Wings
  resolves the container's address on the Docker network, so port `22042` stays unpublished and is
  reachable only from the node. This is a meaningful improvement over serving an admin panel on the
  public game port.
- **There is no second credential to manage.** On first start the plugin writes
  `calagopus/admin.json` into the server directory with its port and a freshly generated bearer
  token. The panel reads that file through the Wings file API and authenticates itself. Operators
  configure nothing.

Authorisation is the panel's: routes live under `add_client_server_api_router`, so a request must
already carry a valid panel session with access to that server, and each handler additionally checks
a permission node before doing anything.

## Permissions

Registered as the server permission group `impostor`, assignable to subusers like any built-in:

| Node | Grants |
| ---- | ------ |
| `impostor.read` | Viewing lobbies, players and the ban list |
| `impostor.broadcast` | Sending chat to one lobby or all of them |
| `impostor.kick` | Disconnecting players |
| `impostor.ban` | Banning / unbanning IP addresses |
| `impostor.manage-games` | Closing lobbies, toggling public/private |

Every mutating route also writes a server activity log entry (`server:impostor.*`), so actions are
auditable in the panel's existing activity view.

## Installing

### 1. The Impostor plugin

```bash
cd plugin/Impostor.Plugins.CalagopusAdmin
dotnet publish -c Release
```

Copy `bin/Release/net8.0/publish/Impostor.Plugins.CalagopusAdmin.dll` into the server's `plugins/`
directory and start the server. On boot it writes `calagopus/admin.json` and logs:

```
[CalagopusAdmin] admin API listening on port 22042
```

Optional environment overrides:

| Variable | Default | Purpose |
| -------- | ------- | ------- |
| `CALAGOPUS_ADMIN_PORT` | `22042` | Change the listen port if something else in the container uses it |
| `CALAGOPUS_ADMIN_TOKEN` | generated | Pin the bearer token instead of letting the plugin generate one |

### 2. The panel extension

Build a `.c7s.zip` from a panel checkout that has this repo linked (see below), then install it the
usual way:

```bash
panel-rs extensions export dev.yanpla.impostor
```

### 3. Restrict the tab to Impostor servers

The **Impostor** tab is registered for every server. To show it only where it belongs, use
**Admin → Egg Configurations** and include `/impostor` in the route order for your Impostor egg (and
leave it out elsewhere). That is the panel's supported mechanism for per-egg route visibility.

On a server without the plugin the page is harmless — it just reports that the admin plugin was not
detected.

## Development

```bash
nix develop                              # rust, node 24, pnpm, dotnet 8
./scripts/link-panel.sh ../calagopus-panel
```

`link-panel.sh` wires this repo into a [calagopus/panel](https://github.com/calagopus/panel)
checkout the way `panel-rs extensions init` would, but pointing back here so edits are picked up
without copying. Then, from the panel:

```bash
cd frontend && pnpm install && pnpm build   # required: the Rust `shared` crate embeds frontend/dist
SQLX_OFFLINE=true cargo clippy -p dev_yanpla_impostor
cd frontend && pnpm build:ci
```

After changing any translation key, regenerate the shipped JSON and commit it:

```bash
./scripts/build-translations.sh ../calagopus-panel
```

### Notes on the dev linking

Three things in `link-panel.sh` exist because this repo lives *outside* the panel tree, and are
worth understanding if you touch that script:

- `backend-extensions/<id>` is a **real directory of symlinks**, not a symlink. The panel's
  `resync_extension_list` walks that directory with `DirEntry::file_type()`, which does not follow
  symlinks, so a symlinked extension directory is silently skipped.
- `extension/frontend/node_modules` is linked to the panel's. Bundlers resolve through symlinks to
  the real path, so walking up from here would never reach the panel's dependencies.
- `extension/frontend/tsconfig.json` is generated with an **absolute** path to the panel's
  `frontend/src`. The panel generates this file with a relative path that assumes an in-tree
  extension; vite resolves the `@/` alias via the tsconfig nearest the importing file.

The extension ships its own `public/translations/en/dev.yanpla.impostor.json` rather than relying on
the panel's `pnpm build:translations`, because that script discovers extensions with Node's
`fs.glob`, which does not traverse symlinked directories — and `frontend/extensions/<id>` always is
one.

## Plugin API

Spoken only by the panel backend, over the tunnel, with `Authorization: Bearer <token>`.

| Method | Path | Body |
| ------ | ---- | ---- |
| `GET` | `/v1/state` | — |
| `POST` | `/v1/broadcast` | `{ message }` |
| `POST` | `/v1/game/message` | `{ game_code, message }` |
| `POST` | `/v1/game/close` | `{ game_code, reason? }` |
| `POST` | `/v1/game/privacy` | `{ game_code, is_public }` |
| `POST` | `/v1/player/kick` | `{ client_id, reason? }` |
| `POST` | `/v1/player/ban` | `{ client_id, reason? }` |
| `POST` | `/v1/ban/ip` | `{ ip, reason? }` |
| `POST` | `/v1/unban/ip` | `{ ip }` |

`/v1/state` returns server info, totals, lobbies (with their players), all connected clients and the
ban list in one response, so the page polls a single endpoint.

Two behaviours are worth calling out because they differ from what the names suggest:

- **`/v1/game/close` disconnects everyone in the lobby.** Impostor has no "end this game" primitive;
  a game exists as long as players are in it, so closing a room means removing them.
- **Bans are enforced on connect, not per lobby.** `IGame.BanIp` only affects a single lobby, so the
  plugin keeps its own list in `calagopus/bans.json` and rejects banned addresses in an
  `IClientConnectedEvent` handler. Addresses are normalised so an IPv4-mapped IPv6 address
  (`::ffff:1.2.3.4`, what a dual-stack socket reports) matches the plain IPv4 form — otherwise a ban
  entered from the panel would silently fail to match the player on reconnect.

## Security notes

- The admin port is unpublished and reachable only from the node; the bearer token gates it against
  anything else on the same Docker network.
- `calagopus/admin.json` is written `0600` and holds the token. It sits in the server's data
  directory, so **anyone you grant panel file-manager access to can read it**. Treat `files.read` on
  an Impostor server as equivalent to holding the admin token.
- Deleting `calagopus/admin.json` and restarting rotates the token; the panel notices the resulting
  401, drops its cached copy and re-reads the file.

## Licence

MIT.
