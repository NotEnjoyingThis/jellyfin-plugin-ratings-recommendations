# Changelog

All notable changes to this project are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html) (plugin version `X.Y.Z.0`).

The section of each version is used for the GitHub Release notes and the `changelog` field of `manifest.json`.

## [Unreleased]

## [1.0.2] - 2026-12-02

### Fixed
- `GET /RatingsRecs/Ratings?itemIds=` accepts at most 200 ids: with more, the URL was longer than the server accepts
  and the answer was `414 URI Too Long` instead of a clear error. The web client already sends 100 at a time.
- Deleting a user while one of their ratings is being saved no longer leaves that user's rating file behind.
- A Favourite turned on by a +3 and then removed and added again in another app is now yours: lowering or removing the
  +3 no longer turns it off.
- CSV import and "copy to seasons" follow the same Favourite rule as a rating given on the item's page: a +3 that turns
  the heart on turns it off again when it goes, and an import that lowers such a +3 turns the heart off. Before, an
  import could make the plugin forget a heart it had turned on.

### Changed
- The release workflow also runs the web client tests before publishing.

## [1.0.1] - 2026-12-02

### Security
- CSV import no longer matches, and CSV export no longer describes, items in libraries you cannot see or blocked by
  parental control.
- "Recommended for you" and "Watched, to rate" in Home Screen Sections only show your own rows (or any user's to an
  administrator), also with Home Screen Sections versions older than 3.0.3.0.
- CSV export writes titles starting with `=`, `+`, `-` or `@` as text, so spreadsheets do not run them as formulas.
- Web client: markup inside an item overview can no longer reach request URLs or pose as the plugin's widgets.
- Replaced 10.11 suggestions are sent with `Cache-Control: private, no-store`; user names are no longer logged at every
  recomputation.

### Fixed
- An unexpected error while registering with File Transformation, Home Screen Sections or Plugin Pages no longer stops
  Jellyfin from starting (10.11) or shuts it down (12): the hook switches itself off and the settings page shows it.
- Rating files are flushed to disk before they replace the old one, a backup of the previous version is kept and used if
  the file is unreadable, and a failed save no longer leaves unsaved ratings in memory.
- A rating and its copy onto Jellyfin's own rating, like and Favourite can no longer interleave with another change of
  the same user.
- Importing Favourites writes the rating file once instead of once per Favourite.
- CSV import is limited to 20,000 rows and 1,000 errors and no longer holds a 10 MB buffer.
- Ratings of items that were deleted or are no longer visible keep counting for your taste, as designed (they are never
  recommended). Items removed before this version are not covered.
- "Both" series mode no longer turns "watched" or "abandoned" on a series into ratings of its seasons.
- Web client: the rating popup keeps the keyboard focus order (Tab, Escape, focus back on the button) and works with
  screen readers on touch devices; empty or failed rows are no longer requested again on every page change.
- Jellyfin 12 "More like this": the provider is never removed from libraries (it returns nothing where it is not
  selected), every available provider is written in the order so the library editor no longer moves another one above
  it, and the settings page shows where another provider actually runs first.
- CSV import reports unclosed quotes, reads semicolon-separated files and accepts only ISO dates.
- Switching the plugin off makes it inert (API, Home Screen Sections rows, listeners, recomputations).
- The rating store does no disk work while Jellyfin starts, loads each file once and skips invalid entries; files from a
  newer plugin version are never moved aside (changes to them answer 409); deleting a user deletes their files.
- An empty File Transformation payload leaves `index.html` unchanged; companion plugin calls try every loaded copy.
- Hearts set through `POST /UserItems/{id}/UserData` count as Favourites; a change from another app at the same moment
  as one of ours is no longer ignored; a failed copy onto Jellyfin's own fields leaves its cache unchanged.
- A failed on-demand computation is retried at the next request.
- A Favourite turned on by Amazing is turned off when that rating is removed or lowered to Good (one you had before
  stays); removing a heart in another app removes the implicit +3 also while "a heart from other apps counts" is off.
- Recommendations: "because you liked X" never names a title that was only watched; specials are not the best or start
  season; the cold start counts only the ratings the engine uses; movies already started are not recommended.
- Jellyfin 10.11 override: honours `mediaType`, changes `/Movies/Recommendations` only when every category is reordered,
  returns all fields, and switches itself off on an unexpected signature or answer.
- Jellyfin 12 provider: fills any limit, so negatively rated titles never come back above 200 items.
- Negative engine weights count as 0; a failed settings save shows an error.
- The recomputation task stops between phases, reports progress, fails when every user fails, and shutdown waits for it.
- Web client: leaving a page closes the rating popup; ratings changed on another device show up on the next visit;
  changes only in the header or the now-playing bar (TV clock) no longer trigger a scan; "For you" restores its host page.
- Accessibility: the rating button is a disclosure button with the remove gesture described, Esc always closes the
  popup, the chosen level and the focus ring are outlines (also in forced-colors mode), "For you" keeps the focus across
  tabs and marks the current one, icons are hidden from screen readers, announcements are reliable.

### Changed
- Recommendations are recomputed only when a movie or an episode becomes watched, or when a setting the engine uses
  changes (not for row sizes, names, menu or delivery options), and never twice at the same time.
- Faster recomputation: on Jellyfin 10.11 people are cached per item; library queries load no images and user data only
  where needed; every episode is read once per full recomputation instead of once per user (whole-series mode);
  "Watched, to rate" no longer loads the items it skips.
- Release workflow: build and publish run as separate jobs with the least permissions, actions are pinned, and the
  manifest entry uses the `build.yaml` and `CHANGELOG.md` of the tag.
- Release workflow: the manifest push retries after a rebase, a build that is not the lowest must target `<major>.0.0.0`;
  CI pins the SDK, Node and runner image, skips release tags and runs the web client tests.
- Documentation: exact data path, per-user export, removing the plugin and its data, administrator access, the current
  API, and the Jellyfin 12 library editor checkbox (no effect).

## [1.0.0] - 2026-11-11

First release. Requires Jellyfin 10.11.9+ or 12.0+.

### Added
- 4-level rating (Hate it -3, Watchable -1, Good +1, Amazing +3) instead of the Favourite heart in the web client,
  given on the item page only, in the Legacy and Modern layouts (needs File Transformation). Monochrome outline icons.
- Cards everywhere (home, libraries, "For you", similar rows) show a small read-only badge with your rating; unrated
  items show nothing.
- Ratings mirrored onto Jellyfin's `Rating`/`Likes` and Favourites; a heart set in other apps counts as +3.
- Local, content-based recommendations from what you liked and disliked (genres, directors, actors, writers, tags,
  studios, decades, collections), with explanations and diversity.
- "Watched, to rate": what you watched but have not rated yet (also before installing the plugin), most recent first.
- "For you" page, "Recommended for you" and "Watched, to rate" home rows (Home Screen Sections or the plugin script) and a
  "Similar, picked for you" row on detail pages.
- TV series rating modes: whole series, per season or both, with per-season features from the episodes' credits.
- Jellyfin 12: native "More like this" provider ranked with each user's taste (also in TV and mobile apps), per library.
- Jellyfin 10.11: optional override of Jellyfin's suggestions (off by default).
- Settings page in English and Italian: rating names and values, engine weights, delivery options, status of every
  integration, startup compatibility check; tools to import Favourites, export/import ratings as CSV, recompute and
  preview recommendations.
- REST API under `/RatingsRecs` (ratings, recommendations, "rate these", similar items, preferences, CSV).
