# Changelog

All notable changes to this project are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html) (plugin version `X.Y.Z.0`).

The section of each version is used for the GitHub Release notes and the `changelog` field of `manifest.json`.

## [Unreleased]

### Security
- CSV import no longer matches, and CSV export no longer describes, items in libraries you cannot see or blocked by
  parental control.
- "Recommended for you" and "Watched, to rate" in Home Screen Sections only show your own rows (or any user's to an
  administrator), also with Home Screen Sections versions older than 3.0.3.0.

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

### Changed
- Recommendations are recomputed only when a movie or an episode becomes watched, and never twice at the same time.
- Faster recomputation: on Jellyfin 10.11 people are cached per item; library queries load no images and user data only
  where needed; "Watched, to rate" no longer loads the items it skips.
- Release workflow: build and publish run as separate jobs with the least permissions, actions are pinned, and the
  manifest entry uses the `build.yaml` and `CHANGELOG.md` of the tag.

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
