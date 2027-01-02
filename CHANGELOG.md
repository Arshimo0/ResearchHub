# Changelog

All notable changes to ResearchHub. The format follows [Keep a Changelog](https://keepachangelog.com), and the project uses [Semantic Versioning](https://semver.org).

## [Unreleased] (heading toward 0.2.0)

### Security
- Refresh tokens are stored as SHA-256 hashes, so a leaked database does not reveal usable tokens. Existing sessions keep working.
- Reuse detection: presenting an already-used or logged-out refresh token after a short grace period ends every active session of that user. The web app copes with two tabs refreshing at once.
- Password hashes use 600,000 PBKDF2 iterations. Hashes made with fewer are upgraded at the user's next successful login.
### Added
- React + TypeScript web app in `client/`: sign up and log in, projects, papers with filters and search, notes, and tasks.
- `GET /api/projects/{id}/tags`: a project's tags with paper counts.
- `POST /api/auth/logout`: revokes a refresh token.
- `PATCH /api/projects/{id}/status` and `PATCH /api/projects/{id}/members/{userId}`: change a project's status and a member's role.
- Client CI workflow (`.github/workflows/client.yml`).
- Rate limiting: a per-client limit on every endpoint, stricter on login, registration and user lookup. Over the limit returns `429` with `Retry-After`.
### Changed
- **Breaking:** `GET /api/papers/search` returns `{ items, total, limit }` instead of a plain list.
- Removing a member unassigns their unfinished tasks in that project, in the same transaction.
- Validation messages are plain sentences ("Name is required."), always in English.

### Fixed
- Lists could come back in an arbitrary order. Every list now has a fixed order, with ids as tie-breakers.

## [0.1.0]

First release: the backend MVP (authentication, projects, papers and tags, notes, tasks, search, CI, documentation).