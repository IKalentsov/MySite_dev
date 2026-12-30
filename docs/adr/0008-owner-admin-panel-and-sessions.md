# The owner-only admin panel and server-side sessions

Accepted: 2026-12-15.

[ADR-0007](0007-content-seeding-through-a-command.md) made the seed command the only way content
entered PostgreSQL. That was right for the public first phase, which deliberately had no write
surface. The first write scenario is now the owner editing the site from a browser: one profile and
portfolio projects, including drafts, publication, the stack and deletion. ADR-0006 said that
authentication would be written from scratch for this scenario, and this ADR records the model it
was written with.

## Decision

- **One owner account; no registration, roles or default password.** The account is created or
  replaced only by the backend command `dotnet run --project src/MySite.Web -- password`. The
  password is read from the terminal without echo or from redirected stdin, never from an argument
  and never printed; it must be at least 12 characters. The repository and configuration hold no
  password. A repeated run replaces the password and revokes every session.
- **Password storage is salted PBKDF2-HMAC-SHA256** through the platform implementation
  (`Rfc2898DeriveBytes.Pbkdf2`), with a random 16-byte salt and 210 000 iterations; verification
  compares the derived keys in constant time. Only the Base64 hash, salt and iteration count are
  stored in `owner_accounts`; neither the password nor its hash appears in API responses or logs.
- **Sessions are server-side and opaque.** A successful sign-in creates a 32-byte random token
  returned once to the caller. PostgreSQL stores only the SHA-256 hash of the token in
  `admin_sessions`, together with its owner and an absolute expiry 3 hours after issue. The expiry
  is never extended. Sign-out deletes the row immediately. An expired, revoked, forged or malformed
  token gets the same RFC 7807 401; the client cannot tell them apart.
- **The backend accepts the token only as `Authorization: Bearer <token>`.** One middleware
  protects every route under `/api/v1/admin` except the sign-in POST; it never reads a cookie.
  Sign-in attempts are rate limited on the server per client address (10 per minute by default,
  configurable as `Admin:LoginAttemptsPerMinute`) and answer 429 ProblemDetails.
- **The browser never talks to the admin API directly.** Next.js server actions and Server
  Components call the backend server-to-server. The token is kept in an HttpOnly, SameSite=Lax
  cookie with `Path=/admin` (Secure outside local development) and never reaches client
  JavaScript, a URL or the logs. An API 401 clears the cookie and sends the browser to the sign-in
  screen with an explicit "not saved" notice; a save is never reported as successful. Admin pages
  are dynamic and send `Cache-Control: private, no-store`.
- **The admin API is a resource contract under `/api/v1/admin`**: `POST/GET/DELETE
  /session`, `GET/PUT /profile`, `GET/POST /projects`, `GET/PUT/DELETE /projects/{id}`. Admin
  DTOs are separate from the public ones and include all translations, drafts and the stable project
  identifier. A write is a full replacement of the resource with its translations and stack in one
  transaction. A link conflict answers 409 and changes nothing; a missing resource 404; invalid
  input 400 with field-keyed errors. A new project is always a draft.
- **Content rules live once in Application** (`ContentRules`) and both the seed validator and the
  admin write validator use them: required non-empty text, headline/title 200, summary 500,
  an absolute HTTP or HTTPS link without a product length limit, stack item 100 and non-empty, only `ru`/`en`, Russian
  required, English optional as a whole. Absent English is an absent translation row, never an
  empty string; the public read keeps the ADR-0005 fallback to Russian.
- **The link is unique among stored projects** (database unique index). The project is managed by
  its stable identifier, so changing its link edits the same row; a duplicate is a 409, not a silent
  overwrite. The admin list uses the public order (year descending, sort order, identifier) but has
  no publication filter and no pagination.
- **Seed is demoted to initial fill, test fixture and an explicit reset from the file.** The
  routine way to edit live content is the admin panel and PostgreSQL directly. The seed command is
  unchanged in mechanics; rerunning it can overwrite or restore content edited in the panel. The
  documentation says so next to both commands.

## Considered options

- **Authenticate the API with the cookie** — rejected: the API is a separate service and must not
  trust ambient browser credentials; the cookie exists only between the browser and Next.js.
- **JWTs or a hosted identity provider** — rejected: one owner, no roles, no external service; a
  server-side opaque session is smaller, revocable immediately and keeps the token out of storage
  that can be replayed after sign-out.
- **Keeping the JSON file as the live source and syncing it** — rejected: the owner asked to manage
  the site without editing files or running commands. The file stays a reviewable starting point
  and explicit reset, not a mirror.

## Consequences

The public API and public pages keep their shape and stay anonymous. The schema gains
`owner_accounts`, `admin_sessions` and the unique index on `projects.link` through one generated
migration. The later `UnlimitedProjectLinks` migration moves uniqueness to the SHA-256 digest
of the full stored link so that long URLs fit the index. The backend composition adds the admin controllers, the session middleware, the login
rate limiter and the password command; the frontend gains the Russian-only `/admin` area with
server actions. A lost password is replaced by rerunning the command on the machine, not by email.
There is one owner, no collaboration, no audit trail and no version history — deliberate limits of
this first slice.
