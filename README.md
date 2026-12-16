# kuv-api

## Database configuration

The API uses PostgreSQL through Entity Framework Core. Keep the connection string out of source control.

For local development, set it as a user secret:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<your PostgreSQL connection URL>"
```

For deployment, set the `ConnectionStrings__DefaultConnection` environment variable instead.

## Token configuration

Token lifetimes are set in the `Jwt` section of `appsettings.json`:

- `Jwt:AccessTokenMinutes`: minutes an access token is valid (default `15`).
- `Jwt:RefreshTokenDays`: days a refresh token is valid (default `7`). Each refresh issues a new one with the whole lifetime again, so a session only ends after that many days without using the app.

A user can be signed in on many devices at once: each login is a row of `RefreshTokens` (`Models/Entities/RefreshToken.cs`) with the hash of its refresh token and when it expires, so signing in somewhere does not sign out anyone else using the same account. A refresh replaces the row it used with a new one, and the user's expired rows are deleted whenever they get new tokens.

## Sessions and Google sign-in

Everything under `/session` is public (no token needed). Whichever way a user gets in, they end up with the API's own access and refresh tokens (`TokenResponse`), so the rest of the API does not know how the user signed in.

| Endpoint | What it does |
|---|---|
| `POST /session/register` | Creates an account with a username, email, age (`0`-`150`) and password. A `409` says which of the email or the username is taken. |
| `POST /session/login` | `{ username, password }`. The `username` field accepts the username **or the email**, ignoring case. A Google-only account answers `401` with a message saying to use Google. |
| `POST /session/refresh` | Exchanges a refresh token for a new pair (each refresh token works once). |
| `POST /session/google` | `{ idToken }` with the ID token Google gave the browser. Answers `{ status: "signedIn", tokens }`, or `{ status: "needsProfile", signupToken, email }` when no user has that Google account yet. |
| `POST /session/google/complete` | `{ signupToken, age, username }`. Creates the account and answers the tokens. |
| `GET /session/username-available?username=` | `{ available }`, ignoring case. `400` when it is not 3 to 50 characters. |
| `GET /session/email-available?email=` | `{ available }`, ignoring case. Accounts made with Google count. |

How `POST /session/google` decides (`Services/GoogleAuthService.cs`):

1. The ID token is checked with Google (signature, issuer, expiry, and that its audience is `Google:ClientId`). Google must also have verified the email.
2. A user with that Google id (`Users.GoogleId`) signs in.
3. Otherwise a user with the same email (ignoring case) **is linked**: their `GoogleId` is saved and they sign in. If that user is already linked to a different Google account the answer is `409`.
4. Otherwise nothing is created yet. The API answers `needsProfile` with a `signupToken`: a short-lived JWT (15 minutes) signed by the API that remembers the verified Google id and email. Its audience differs from the access tokens', so neither can be used as the other. The client asks for the age (`0`-`150`) and a unique username (`3`-`50` characters, compared ignoring case), then calls `/session/google/complete`.

The web app asks for the age and the username in the same two steps whichever way the user signs up: with a password it first takes the email and password (checking `email-available`), then the two steps, then calls `register`; with Google it calls `google`, then the two steps, then `google/complete`. Username and age rules live in `UserService` and are shared by both.

Accounts created with Google have no password (`Users.Hashword` is null) and can only sign in with Google. Linked accounts keep their password.

Configuration: set `Google:ClientId` (environment variable `Google__ClientId`) to the OAuth client ID of the Google Cloud project; for local development put `Google__ClientId=...` in `.env`. Deployment fills it from the `GOOGLE_CLIENT_ID` repository variable (`Deploy/kuv-api.env`). Without it, `/session/google` answers `500` and password login keeps working. The same client ID goes in the web app's `environments/*.ts`. No client secret is needed: the API only verifies tokens, it never talks to Google on the user's behalf.

The migration `AddTimestamps` adds `Users.CreatedAt` and `Users.UpdatedAt` (existing users get the migration time); apply it with `dotnet ef database update`.

The migration `AddGoogleSignIn` adds `Users.GoogleId` (unique) and makes `Users.Hashword` nullable; apply it with `dotnet ef database update`.

## CORS

Browsers may call the API only from the origins listed in `Cors:AllowedOrigins` (`appsettings.json`: `https://kuv.lol`; `appsettings.Development.json` adds `http://localhost:4200`). Any header and method is allowed. To add an origin, edit that list or set `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1`... as environment variables.

## Cube sockets (live commands)

The API routes messages between cubes and the web app over WebSockets. It only routes, with one exception: `run_creation` (below). Every frame, in both directions, is one JSON text message `{ "name", "id"?, "replyTo"?, "payload"? }` (`Models/Messages/CubeMessage.cs`).

| Endpoint | Who | Authentication |
|---|---|---|
| `GET /ws/cube?cubeId=<id>` | a cube | `Authorization: Bearer <Cubes:Secret>` |
| `GET /ws/client?cubeId=<id>&access_token=<JWT>` | the web app | the user's access token (in the query because browsers cannot set headers on a WebSocket; it is checked once, when connecting) |

- A client's message is forwarded to its cube as a **command** (the server adds an `id`). If the cube is not connected the client gets an `error` with `code: "cube_offline"` and `replyTo` the command's id; nothing is queued.
- What a cube sends is forwarded to **every client** of that cube (its `reply` carries `replyTo`).
- `run_creation` (`{ "creationId": number }`) is not forwarded as it is: the server reads that creation's `program.json` (the user must be allowed to see it, as for `GET /creations/{id}`) and sends it to the cube as `run_program`, keeping the command's `id`. The cube answers `program_status` as usual. If the payload has no creation id the client gets `invalid_payload`; if the creation does not exist or is private, `creation_unavailable`. This way the browser sends a few bytes instead of the whole program, which can be several MB.
- A message from a client or a cube may be at most 1 MiB (`SocketLink`). What the server sends has no such limit, so a cube must accept large frames (kuv-cube takes up to 64 MiB).
- The server tells clients `cube_status` (`{ "online": bool }`) when they connect and whenever the cube connects or disconnects. A second connection of the same cube id replaces the first.
- `Cubes:Secret` (set `Cubes__Secret`) is the secret every cube uses; without it no cube can connect.
- `ICubeDirectory` decides who is a valid cube and who may talk to which cube. `ConfigCubeDirectory` has no database: one shared secret, and every signed-in user may use every cube. When devices are stored, implement `ICubeDirectory` over them and swap it in `Program.cs`.
- The hub (`CubeHub`) keeps its connections in memory, so it works with a single API instance.

## Profiles and follows

Every endpoint needs `Authorization: Bearer <access token>`, except `GET /users/{id}/photo`. What a profile says (whether two users follow each other) depends on who asks, so the answers are always "as the signed-in user sees them" (`Services/ProfileService.cs`).

| Endpoint | What it does |
|---|---|
| `GET /users/me` | The signed-in user's profile, with their email. |
| `PUT /users/me` | Changes `bio` (up to 280 characters). A blank bio is cleared. |
| `PUT /users/me/photo` | Sets the profile picture: a multipart form with a `photo` file (PNG, JPEG, WebP or GIF, up to 300 KB). Answers the profile. |
| `DELETE /users/me/photo` | Removes the profile picture (doing it with none changes nothing). Answers the profile. |
| `GET /users/{id}/photo` | The picture itself. **No token needed**, so a plain `<img>` can load it. `404` when the user has none. |
| `GET /users?search=<text>` | Up to 20 users whose name contains the text (not the signed-in user). |
| `GET /users/{id}` | A user's profile, without their email. |
| `GET /users/{id}/followers` | Who follows the user, the most recent first. |
| `GET /users/{id}/following` | Who the user follows, the most recent first. |
| `PUT /users/{id}/follow` | The signed-in user follows them (doing it twice changes nothing). |
| `DELETE /users/{id}/follow` | The signed-in user stops following them. |

- A profile (`ProfileResponse`) has `id`, `username`, `email` (only your own), `bio`, `photo`, `followers`, `following`, `followsYou`, `youFollow` and `isYou`.
- A list entry (`UserSummaryResponse`) has `id`, `username`, `bio`, `photo`, `followers`, `followsYou` and `youFollow`. `followsYou && youFollow` means they follow each other.
- `photo` is `null` when the user has no picture, otherwise a **path on this API** such as `/users/7/photo?v=639304580747926611`: put the API address in front of it. `v` is the moment the picture was saved, so the address changes whenever the picture does.
- A follow is a row of `Follows` (`Models/Entities/Follow.cs`) keyed by the pair, so it exists once; a database check stops a user from following themselves.
- The migration `AddProfilesAndFollows` adds them; apply it with `dotnet ef database update`.

### Profile pictures

Pictures are not in the database. Each is a file in the file store, in `pfp/`, named after the user's id and the type of the image (`7.png`, `7.jpg`, `7.webp` or `7.gif`); a user has at most one, and a user has a picture when its file exists (`Services/ProfilePhotoService.cs`).

- The type is read from the first bytes of the file, never from its name or the `Content-Type` the client sends, so a file that is not really an image is refused (`400`) and the served `Content-Type` is always right. Pictures are served with `X-Content-Type-Options: nosniff`.
- `GET /users/{id}/photo` answers `Cache-Control: public, max-age=31536000, immutable` when the address has `?v=` (the ones the profiles give) and supports `If-Modified-Since`.
- The pictures are public to anyone who knows a user id, which is no more than any registered account can already see (registration is open).
- See [File storage](#file-storage) for where `pfp/` and `creations/` physically live. Back that folder up with the database.

## File storage

Programs, videos and profile pictures are files, not database rows, and they go through one `IFileStore` (`Services/Files/`). Since the database is shared by every API that connects to it, the files must be too, so there are two stores:

- **`Remote`** (default): the files live on the VPS. The API reads and writes them over HTTP at `Files:RemoteUrl` (`https://files.kuv.lol/`), which is a WebDAV folder shared by nginx on its own host, so an API on a laptop sees the same files as the one on the server. It needs `Files:RemoteKey`.
- **`Disk`**: the files live in a folder of this machine, `Files:Root` (default `uploads/` next to the binaries). The server uses it, and a laptop can use it to work with no connection.

| Setting | Meaning |
| --- | --- |
| `Files__Mode` | `Remote` (default) or `Disk` |
| `Files__RemoteUrl` | Address of the shared folder, default `https://files.kuv.lol/` |
| `Files__RemoteKey` | Password of the shared folder. Put it in your local `.env` (git-ignored), never in a committed file |
| `Files__Root` | Folder used in `Disk` mode |

- **Working offline:** set `Files__Mode=Disk` in `.env` and restart. Files saved in that mode stay on your machine; the server will not find them, and they are not uploaded when you go back to `Remote`.
- **On the server** the API runs with `Files__Mode=Disk` and `Files__Root=/var/www/kuv-files`. They are in `Deploy/kuv-api.env`, the template every deploy turns into the server's `kuv-api.env` (overwriting it, so never set them by hand there), and nginx serves that same folder at `https://files.kuv.lol/` with HTTP basic auth (user `kuv`, password = the key). If `Files__Mode` were missing there, the API would try to call itself, so it refuses to start without `Files__RemoteKey`.
- **nginx** (`/etc/nginx/conf.d/kuv-client.conf`, the `files.kuv.lol` block, with a proxied DNS record in Cloudflare): `root /var/www/kuv-files` and a `location /` with `dav_methods PUT DELETE`, `create_full_put_path on`, `auth_basic` against `/etc/nginx/kuv-files.htpasswd`, `client_max_body_size 110m`. The folder `/var/www/kuv-files` is owned by `root:kuv-files` with the setgid bit; `nginx` is in that group and the API service runs with `UMask=0002` (`/etc/systemd/system/kuv-api.service.d/files.conf`), so both can replace and delete each other's files. SELinux label: `httpd_sys_rw_content_t`.
- **Debug view** (`https://peek.kuv.lol/`): the same folder, read only (`GET`/`HEAD`, anything else is `403`), with folder listing and **no password**, to look at what is stored straight from the browser. It shows **private creations and their programs too**, so anyone who knows the address can read everything. It has its own proxied DNS record in Cloudflare. If that ever matters, put a login in front of it (Cloudflare Access, or `auth_basic` in its nginx block).
- To rotate the key: `openssl rand -hex 32`, write `kuv:$(openssl passwd -apr1 KEY)` to `/etc/nginx/kuv-files.htpasswd`, reload nginx, and update every `.env`.
- The folder is **data, not part of the deploy** (it is outside `/var/www/kuv-api`). Back it up with the database.

## Creations

A creation is split in two. **The database describes it** (`Models/Entities/Creation.cs`): owner, title, description, visibility, whether it has a video, and when it was created and updated. **Its folder holds the program**: `creations/{id}/` in the file store has `program.json` and the preview video, recorded twice by the web app: over the dark background (`preview-dark.webm` or `.mp4`) and over the light one (`preview-light.webm` or `.mp4`), so each theme shows the cube on its own background. Saving new videos deletes the old ones first, whatever their extension, so they are always replaced. Folders of creations recorded when there were thumbnails may still hold a `thumbnail.png`, which nothing reads any more. Each creation lives in its own folder and deleting it deletes the folder (`Services/CreationStorage.cs`).

```
creations/7/
├── program.json        the complete program (see below)
├── preview-dark.webm   the recording of the last save, over the dark background
└── preview-light.webm  the same, over the light background
```

### The program file

`program.json` is the complete program of the cube: the program it runs and the environment (stage) it runs on. Its format is defined by [`Schemas/program-file.schema.json`](Schemas/program-file.schema.json) (JSON Schema 2020-12, embedded in the API), and `Services/ProgramFileValidator.cs` checks every program file against it before anything is stored; a document that does not follow it is refused with `400` and a message saying where (`/program/scripts/0/trigger/seconds: 0 should be greater than 0`).

```json
{
  "version": 1,
  "program": { "version": 1, "objects": [], "scripts": [ { "trigger": { "type": "start" }, "blocks": [] } ] },
  "environment": { "background": { "FRONT": ["#000000", "..."] }, "brightness": { "objects": 1 } }
}
```

- The schema fixes the structure: `version`, `program` (`version`, `config`, `objects` as `create` blocks, `scripts` with a trigger and blocks that have an `op`) and `environment` (`background`, `backgrounds`, `startBackground`, `brightness`). Pictures are 64 × 64 colors written `#RRGGBB`, like the ones in the blocks.
- The fields of each block are **not** in the schema: they are checked by the engine (`kuv-client/src/app/cube/engine/blocks`), so they live in one place only. When the structure changes, change the schema, `program.ts` in the client and the Python port together, and bump `version`.
- Each object (`create` block) of `program.objects` may carry an `id`: text the web app gives it when it is drawn, which stays the same when the object is renamed. It is how the library of objects follows an object from one save to the next (see below); the engines accept it and do nothing with it. Each background of `environment.backgrounds` may carry an `id` too, and a `design` that says how its picture was made; the engines only use its `name` and `images`.

### Feed

The home page of the web app is a feed of categories. Each category has its own endpoint under `/feed` (`Controllers/FeedController.cs`, `Services/FeedService.cs`) and needs a token. They only ever return **public** creations, with the author's username and picture. Each creation has `id`, `title`, `description` (or null), `authorId`, `authorUsername`, `authorPhoto` (a path on the API, or null), `hasVideo`, `createdAt`, `likes` (how many users liked it, the viewer included) and `likedByViewer`; its video is at `/creations/{id}/video?theme=dark` (or `light`).

| Endpoint | What it does |
|---|---|
| `GET /feed/top` | The top creation, which the home page shows big above the categories: for now, the newest public creation. `204 No Content` when there is no public creation yet. |
| `GET /feed/new` | The newest public creations, the most recent first. |
| `GET /feed/month` | The public creations most liked of the month: by the likes given in the last 30 days (a rolling window, so it does not empty out when a month starts), the most liked first. Only creations liked in those days are in it. |
| `GET /feed/all-time` | The public creations most liked ever, the most liked first. Only creations with at least one like are in it. |
| `GET /feed/following` | The newest public creations of the users the signed-in user follows, the most recent first. |

The lists take `?limit=` (default `20`, between `1` and `50`). In the rankings, ties go to the newest creation; `likes` is always the total of a creation, also in `month`.

### Endpoints

- Lists (`GET /creations/me`, `GET /creations/user/{id}`) return the description of each creation, **without** its program. `GET /creations/{id}`, `POST /creations` and `PUT /creations/{id}` return the description plus `programFile`, the content of `program.json` as an object.
- `POST` and `PUT` are `multipart/form-data` with `title`, `description`, `isPublic`, `programFile` (the program file as JSON text) and optionally the preview: `videoDark` and `videoLight`, the two recordings. They come together or not at all (`400` when only one does). When they come they replace the videos the creation had; in a `PUT`, a missing `programFile` or missing videos leave the stored ones as they were.
- `GET /creations/{id}/video?theme=` serves the recording for `dark` (the default) or `light`; any other theme is `400`. Creations saved when there was a single `preview.webm` serve that one for both themes until their video is generated again. It answers `Cache-Control: private, no-cache` and supports `If-Modified-Since`: browsers keep the video but ask each time whether it changed, so one recorded again shows at once at the same address. It takes the token as `?access_token=` so a `<video>` can load it.
- `GET /creations/{id}/info` returns what describes a creation without its program, in the shape of a creation of the feed (author with picture, `likes`, `likedByViewer`), and `GET /creations/{id}/program` returns its program file alone. They are two calls so the page of a creation can show its details while the program is still loading. Both follow the visibility of `GET /creations/{id}` (`403` for someone else's private creation, `404` when it does not exist).
- `PUT /creations/{id}/like` likes a creation and `DELETE /creations/{id}/like` takes the like back; both answer `204` and do nothing when there is nothing to change (liking twice, or taking back a like that was not given). Liking needs the creation to be visible to the viewer (`403` otherwise); a missing creation is `404`. Likes are stored in `CreationLikes` (`Models/Entities/CreationLike.cs`), one row per user and creation, with when it was given; the migration `AddCreationLikes` creates it, apply it with `dotnet ef database update`.
- The migration `DropCreationPrograms` removed the old `Creations.ProgramJson` and `EnvironmentJson` columns, **deleting the creations saved before programs moved to files** (there was no program file to keep them in). Their loose videos in `creations/*.webm`, if any are left on a server, can be deleted by hand.

### Library of objects

Every object of a creation is also in the **library**, so a user can see the objects of all their creations at once and reuse them. The library is the table `LibraryObjects` (`Models/Entities/LibraryObject.cs`, `Services/LibraryService.cs`): one row per object, with its creation, its `id` from the program (`ObjectId`), its name, its place in the list of objects (`Position`) and its drawing (`Drawing`, `jsonb`: `color`, and `pixels` and `costumes` when it has them; where it starts on the cube stays in the program). The migration `AddLibraryObjects` creates it; apply it with `dotnet ef database update`.

- **The program file is the source of truth.** Every time a creation is saved with a program file (`POST /creations`, or `PUT /creations/{id}` with `programFile`), its rows are brought in line with the objects of the program: new objects get a row, the ones that changed have their row updated, and the rows of objects that are no longer in it are deleted. So editing an object in a creation edits it in the library, and deleting it from the creation deletes it from the library. Deleting the creation deletes its rows.
- Objects without an `id` (programs saved before objects had one) are not in the library until the web app saves them again with one. An object whose id, name (1 to 64 characters) or drawing is not valid makes the save fail with `400`. Drawings follow [`Schemas/object-drawing.schema.json`](Schemas/object-drawing.schema.json), embedded and checked by `Services/ObjectDrawingValidator.cs` (a `DrawingValidator`).
- **Reusing an object** in another creation is up to the web app: it copies the object into the other program with a new `id`, so each creation has its own and they change apart.
- **Common objects** are rows without a creation, offered to every user. The super admins manage them from their panel (see below).

| Endpoint | What it does |
|---|---|
| `GET /objects/mine` | The objects of every creation of the signed-in user, grouped by creation, the creation changed last first: `creationId`, `title` and `objects`, each with `id`, `objectId`, `name`, `drawing` and `updatedAt`, in the order of the program. Creations without objects are left out. |
| `GET /objects/common` | The common objects, in their order, with the same fields. It needs no token. |

### Library of backgrounds

The backgrounds of a creation (`environment.backgrounds`) are in the library too, with the same rules as the objects: the program file is the source of truth, rows follow the `id` of each background, backgrounds without one are left out, names have 1 to 64 characters, and rows without a creation are the common ones. The table is `LibraryBackgrounds` (`Models/Entities/LibraryBackground.cs`, `Services/BackgroundLibraryService.cs`); the migration `AddLibraryBackgrounds` creates it, apply it with `dotnet ef database update`.

The `Drawing` (`jsonb`) follows [`Schemas/background-drawing.schema.json`](Schemas/background-drawing.schema.json): `pictures`, each with its `faces` and its 64 × 64 `pixels` (the program file repeats the picture on every face; here it is once), and `design`, how it was made, when it is a plain color (`{ type: "color", color }`) or a gradient (`{ type: "gradient", points: [ { x, y, color } ] }`), so the web app can edit it again.

| Endpoint | What it does |
|---|---|
| `GET /backgrounds/mine` | The backgrounds of every creation of the signed-in user, grouped by creation, the creation changed last first: `creationId`, `title` and `backgrounds`, each with `id`, `backgroundId`, `name`, `drawing` and `updatedAt`. |
| `GET /backgrounds/common` | The common backgrounds, in their order, with the same fields. It needs no token. |

## Super admins

A super admin (`Users.IsSuperAdmin`) can see every creation, public or private, and record the preview of any of them, whoever owns it: the web app shows them a panel at `/admin` for it. Nobody becomes one through the API; it is set by hand in the database:

```sql
UPDATE "Users" SET "IsSuperAdmin" = true WHERE "Username" = '<username>';
```

`GET /users/me` says whether the signed-in user is one (`isSuperAdmin`, false on every other profile). The endpoints of the panel (`Controllers/AdminController.cs`, `Services/AdminService.cs`) answer `403` to anyone else:

| Endpoint | What it does |
|---|---|
| `GET /admin/creations` | Every creation of every user, the most recent first: `id`, `title`, `authorId`, `authorUsername`, `hasVideo`, `isPublic`, `createdAt` and `updatedAt`. |
| `PUT /admin/creations/{id}/preview` | Replaces the preview of a creation: `multipart/form-data` with `videoDark` and `videoLight`, both required, checked like in `PUT /creations/{id}`, replacing the ones it had. Nothing else of the creation changes. |
| `GET /admin/objects` | The common objects of the library, in their order. |
| `POST /admin/objects` | Adds a common object after the others: JSON with `name` and `drawing` (checked like the objects of a creation). It gets an `objectId` of its own. |
| `PUT /admin/objects/{id}` | Changes the `name` and `drawing` of a common object. `404` when `id` is not a common object. |
| `DELETE /admin/objects/{id}` | Deletes a common object (`204`). Creations that copied it keep their copy. |
| `GET`, `POST /admin/backgrounds` and `PUT`, `DELETE /admin/backgrounds/{id}` | The same for the common backgrounds of the library. |

Super admins also get through the visibility check of `GET /creations/{id}`, and its video, so the panel can read the program of a private creation to record it and show what it recorded.

## EF Core commands

Restore the local EF CLI tool once:

```powershell
dotnet tool restore
```

Create a migration after changing entity classes:

```powershell
dotnet ef migrations add InitialCreate
```

Apply pending migrations:

```powershell
dotnet ef database update
```

To completely reset the database during development, this permanently deletes its data:

```powershell
dotnet ef database drop --force
dotnet ef database update
```

## Error handling

Expected errors are thrown as `KuvException`s (`Models/Exceptions/`), which carry an HTTP status code and a message. Any layer (services, controllers) can throw one; controllers do not catch them.

| Exception               | Status |
|-------------------------|--------|
| `BadRequestException`   | 400    |
| `UnauthorizedException` | 401    |
| `ForbiddenException`    | 403    |
| `NotFoundException`     | 404    |
| `ConflictException`     | 409    |

```csharp
throw new ConflictException("El nombre de usuario o correo ya está registrado.");
```

The global `KuvExceptionHandler` (registered in `Program.cs`) catches them and responds with the exception's status and a body of `{ "message": "..." }`. Any other exception is logged and returned as a generic `500`, without internal details.

Methods never return `null` to signal failure; they throw instead. Nullable reference types are enabled project-wide in `kuv-api.csproj`.

## Project layout

Type-only files live under `Models/`, one folder per kind: `Entities/`, `Exceptions/`, `Requests/`, `Messages/` and `Responses/`. Classes with behavior stay in `Controllers/`, `Services/` and `Data/`.
