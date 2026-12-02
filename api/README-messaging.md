# Canonical Owner messaging API

Messaging is persisted in API-owned tables in the `rentify_api` schema. The API
does not create those tables automatically and does not modify legacy tables.
Review `api/scripts/inspect-rentify-schema.sql`, then review and run
`api/scripts/001-direct-messaging.sql` manually against the intended database.
The SQL script is additive; do not apply it to a live database without an
approved backup/change window.

## Contract

All routes require the cookie session. State-changing `POST` requests require
the antiforgery cookie and `X-CSRF-TOKEN` header obtained from
`GET /api/auth/csrf`.

* `GET /api/messages` returns
  `{ "conversations": [summaries], "unreadCount": 2 }`. A summary contains
  `id`, `otherParticipantName`, `lastMessage`, `lastMessageAt`, `unreadCount`,
  and `ownerOnline`. Each customer sees only their one thread labeled
  `Rentify Owner`; the canonical Owner sees customer threads to respond to.
  There are no listing-specific or customer-to-customer threads.
* `GET /api/messages/unread-count` returns `{ "unreadCount": 2 }`; suitable for
  polling.
* `POST /api/messages/conversations` is customer-only and takes no participant
  identifiers. It creates the customer's one canonical Owner thread; repeat
  calls return the same thread.
* `GET /api/messages/{conversationId}` returns
  `{ "conversation": {...}, "messages": [...] }` and marks incoming unread
  messages as read. Optional `?afterMessageId=456` returns only newer messages
  for polling; incoming unread messages in the thread are still marked read.
  Each message has `id`, `text`, `sentAt`, `isMine`, `isRead`,
  `attachmentName`, and `attachmentUrl`.
* `POST /api/messages/{conversationId}` accepts JSON `{ "text": "..." }` or
  `multipart/form-data` fields `text` and optional single `attachment` file.
  Text is at most 4,000 characters. PNG, JPEG, and PDF files up to 5 MB are
  signature-checked and stored outside the public web root. The metadata and
  download key are persisted with the message.
* `GET /api/messages/{conversationId}/attachments/{messageId}` downloads a
  stored attachment only after checking conversation participation.
* `POST /api/messages/presence` is Owner-only and records a real session
  heartbeat. Call it periodically (recommended every 30 seconds). `ownerOnline`
  is true only while a heartbeat is less than 90 seconds old; otherwise it is
  false. No hard-coded online state is used.

An unrecognized conversation or one belonging to another participant returns
`404`. The only Owner allowed is the configured canonical Owner; Admin role
users and all other Owner IDs are excluded.

## Owner account bootstrap

Owner accounts are separate from customer and Admin roles. Do not infer the
canonical Owner from a listing or Admin ID. The operator must identify and
verify one existing legacy `dbo.admin_users` row, then configure its ID with
`Messaging__CanonicalOwnerId=<verified-id>`. If no suitable row/email exists,
messaging bootstrap is unavailable until an approved identity mapping is
provided. The first credential must also use a random bootstrap code supplied
only through deployment configuration, for example
`OwnerBootstrap__Codes__<verified-id>=<one-time-secret>`. Never commit it.

`POST /api/auth/owner/register` requires `{ "ownerId": <verified-id>, "email":
"verified-owner@example.test", "password": "...", "bootstrapCode": "..." }`.
It checks the configured ID and matching email against the legacy Owner row,
then permits one credential bootstrap. It does not treat all admins or listing
owners as the canonical account. Sign in at
`POST /api/auth/owner/login` with `{ "email": "...", "password": "..." }`;
the response sets the existing HttpOnly `Rentify.Session` cookie with the
distinct `Owner` role. Both routes require CSRF.

The bootstrap path assumes `dbo.admin_users` has `id`, `full_name`, and a
reliable registered `email` column. The repository's target legacy schema has
not been verified. If these assumptions are false, do not configure a guessed
ID; a verified canonical identity mapping/bootstrap process is required.

## Browser workflow

The customer Messages page creates the one canonical Owner conversation when
the customer first opens it. It then displays only that customer's thread.
The verified Owner signs in at `/owner/login`; the first-time setup form is
available at `/owner/login?setup=true` and uses the same canonical ID, email,
and one-time bootstrap code configured for the API. The Owner inbox lists
customer threads so the Owner can reply from the same persistent conversations.
Owner presence is refreshed while signed in.

For local frontend development, set `VITE_DEMO_MODE=false` and run the API at
the configured Vite proxy address (`http://127.0.0.1:5080`). The database
connection, reviewed SQL setup, verified canonical Owner ID, and Owner bootstrap
code must be configured before this workflow can use real accounts or messages.

Attachment bytes are stored on local disk by default under
`App_Data/message-attachments`, outside `wwwroot`; configure
`Messaging__AttachmentDirectory` to a private persistent volume in production.
For multiple API replicas, that path must be shared durable storage or replaced
with a private object store. Message metadata and attachment bytes are not
transactionally atomic; the API deletes a stored file if the message insert
fails, but operators should include the attachment volume in backup/retention
plans.

## Setup notes and limitations

The EF model also maps legacy catalog, account, and booking columns based on
the checked-in API contracts and design notes. `api/scripts/inspect-rentify-schema.sql`
is the preflight; compare mapped columns/types/keys before using the API.
`api/scripts/001-direct-messaging.sql` creates the credential, conversation,
message, and presence tables in `rentify_api` only. No migration or SQL setup
script has been applied; no new table is claimed to exist until reviewed and
explicitly run.
