# Web UI redesign: one screen to see the network and debug it

**Date:** 2026-12-23
**Status:** Draft, awaiting approval

Items marked **(call)** are the author's decisions, not the owner's. All devices and addresses below are made up.

## Why

The owner finds the web app bland. They open it to see what is on the network, then to debug something they found.
Today those are separate pages in stock Bootstrap: every device is the same white card, protocol strings come before
meaning, nothing looks live, and opening a device loses the list.

## Goals

- See at a glance what is on the network, grouped by what things are, with readable names.
- Notice devices arriving and leaving without reloading.
- Debug a device without losing the list.
- Have a look of its own in both light and dark.

**Non-goals:** changes to `mDNSDiscovery.Core`, the CLI, the parsers or scan timing; stored history across restarts;
accounts; new diagnostics.

**This has failed if** it is only the old layout in Fluent components, or if any current capability is lost.

## Approaches considered

| Approach | Trade-off | |
|---|---|---|
| **Fluent UI with a custom device list and map** | Every page's markup changes | **Picked by the owner** |
| Fluent UI throughout | Least CSS, but looks like the Aspire dashboard | |
| Custom design on Bootstrap | Most distinctive, but we build the panel, tabs and grid | |

The owner also approved the one-screen layout. A React or Svelte rewrite was ruled out earlier: it needs a new API
and live-update layer and does not fix the design.

## The screen

```
┌──┬──────────────────────────────┬───────────────────────────┐
│▤ │ 15 devices  ● live   [search]│ Living Room TV         ✕  │
│⌗ │ All  Media  Printers  Storage│ 192.0.2.20 · Chromecast   │
│? │                              │ Overview Services Tools   │
│  │ MEDIA                        │ ───────────────────────── │
│  │ ▣ Living Room TV  Chromecast │ Chromecast   :8009        │
│  │ ▣ Office Speaker  AirPlay    │   model   Example TV      │
│  │ PRINTERS                     │ [Ping] [Ports] [Trace]    │
│  │ ▣ Printer         IPP   NEW  │ > 4 replies, avg 3 ms     │
│  │ STORAGE                      │                           │
│  │ ▢ NAS             SMB  4m ago│                           │
└──┴──────────────────────────────┴───────────────────────────┘
```

**Rail.** Narrow, icons with tooltips and accessible names: Devices, Map, Property reference. About and the
light/dark/system switch sit at the bottom.

**List.** Custom component, not `FluentDataGrid`, which has no grouped rows. Each row has an icon (the device's own
icon when it has one), name, IP address, plain service names and status. Rows are grouped by category with counts.
Category chips and search narrow the list; search covers everything it covers today, including TXT records. One menu
holds the vendor and type filters and every sort offered today; sorting applies within each category. "Clear all"
and "showing 4 of 15" stay. Vendor and exact last-seen time are visible in the row or its tooltip. Ports move to the
panel **(call)**. The Refresh button goes **(call)**: it re-reads the cache and retries icons, and the live list
does both after every scan. Default order is category, then name, so rows do not jump between scans **(call)**;
today's default is last seen.

**Panel.** Docked beside the list, with a button to switch between normal and wide **(call)**. Fluent's
`FluentMultiSplitter` is not used: its script handles only mouse and touch. With nothing selected the list takes the
full width. Below 768px the panel covers the list, with a back button.

**Selection** is `?device=<ip>` (URL-encoded, so IPv6 works) on whichever page is open, `/` or `/network-map`, and
closing the panel removes it. Refresh, back, forward and shared links work. Old `/device/{name}_{ip}` links redirect
to `/?device=<ip>` **(call)**, taking the address after the last underscore. Until the first scan finishes, an
unknown device shows "still scanning"; after that, "not on the network right now". The list stays usable either way.

- **Overview:** name, IP with copy button, vendor, category, last seen, reachability, open ports, open in browser,
  and any raw names that were hidden. Reachability and open ports come from "Query device", as today; until it has
  run they read "not checked yet" **(call)**. Opening a panel sends nothing to the device; it uses an icon only if
  the list has already fetched one. The list keeps fetching icons automatically, as today. "Open in browser" uses
  the first web endpoint's port and scheme, or the plain address if there is none **(call)**.
- **Services:** every advertised endpoint with the record name it came from, friendly name, port, raw service type
  and TXT records, each known key explained by the existing property descriptions. "Query device" stays a manual
  action, because it contacts the device. It is given every endpoint on that IP; today it gets only the first per
  record. Results are reused for 10 minutes, as today, with "Query again" to refresh. Its parsed sections and parser
  errors, with expandable details, appear here, with the property search.
- **Tools:** ping, traceroute, DNS lookup, port scan, certificate, latency, and Wake-on-LAN when a MAC address is
  known, which for AirPlay devices usually means after "Query device". Results appear inline with the command that
  ran, newest first, and are kept per device for the browser session, across list and map, until a full reload.
  Tools call `NetworkDiagnosticsService` directly instead of the app calling itself over HTTP. The port scan keeps
  its current port list, shared with the endpoint. Any tool, query or icon result that finishes after the user has
  switched devices belongs to the device it was started for. The `/api/diagnostics` endpoints stay.

**Map.** Same shell and same panel at `/network-map`. The canvas stays, redrawn: devices clustered by category
within a subnet, coloured to match the list, full names on hover and shortened labels otherwise, fitted to the
window on load and resize. Drag, zoom and the group-by-subnet switch stay; the device, service, subnet and vendor
totals become one line above the map. Clicking a device opens the panel instead of leaving the page. It updates
live, keeping the current pan, zoom and positions; only arrivals and departures change the layout. It draws only
when something changed. Today every refresh starts another endless drawing loop, and leaving the page does not stop
them. IPv6 devices are grouped as "IPv6". The current keyboard-accessible device list and the subnet table remain,
below the canvas.

**Property reference, About, Error, Not found, Reconnect.** Same content, restyled.

## What feeds it

After each scan, `MdnsDiscoveryService` (web app, not Core) publishes one immutable `NetworkInventory` snapshot
**(call)**, which every page reads. It is a deep copy, including endpoints and TXT records. Because the service
builds it, tracking starts with the first scan, whether or not anyone has the site open. Each page moves updates
onto its own circuit with `InvokeAsync`. Categories, names and service names are pure functions over a snapshot.
Four problems in the current code make this necessary:

1. **Endpoints are ignored.** The list and map show only a record's first service, and counts differ between views.
   Everywhere, a device is one IP and a service is one endpoint within one record.
2. **Identity flickers.** Name, icon and type come from whichever record on that IP was seen last, so they can
   change between scans. The inventory decides from all of a device's records, in a fixed order.
3. **Shared mutable data.** Pages read lists that the scan thread changes. Copying on the scan thread, between
   scans, is safe.
4. **Nothing records arrival.** "New" needs a first-seen time.

A device is still identified by IP address, as now. A device whose address changes appears as a new one.

**Category**, first match wins **(call)**:

| Order | Category | Evidence |
|---|---|---|
| 0 | Computers & phones, or Media | Apple model in the TXT records of any endpoint (`model`, `am`, `rpMd`, `md`, any case): `Mac*`, `iMac*`, `iPhone*`, `iPad*` are computers and phones; `AppleTV*`, `AudioAccessory*`, `HomePod*` are media |
| 1 | Printers | `_ipp`, `_printer` |
| 2 | Media | `_googlecast`, `_sonos`, `_spotify-connect`, `_roku-rcp`, `_ecp` |
| 3 | Computers & phones | `_ssh` or `_sftp-ssh`, together with AirPlay or companion-link |
| 4 | Media | `_airplay`, `_raop` |
| 5 | Smart home | `_homekit`, `_hap`, `_hue`, `_matter`, `_matterc` |
| 6 | Storage | `_smb`, unless companion-link is also present |
| 7 | Computers & phones | `_companion-link`, `_ssh`, `_sftp-ssh` |
| 8 | by name | whole words only: printer; tv, roku, chromecast, speaker, sonos, echo, homepod (media); nas, storage, diskstation (storage); hue, bridge, hub, camera (smart home); macbook, iphone, ipad (computers & phones) |
| 9 | Other | everything else |

Rule 0 exists because a Mac and an Apple TV can advertise the same services; only the model tells them apart. If a
device reports both kinds of model, rule 0 is skipped. `MacSamba` does not count: it is Samba's default, not a Mac. Every rule looks at all endpoints, and record order never
matters. A Linux desktop sharing files will be listed under Storage; there is no reliable signal to separate it from
a NAS.

**Name** **(call):** a Chromecast's `fn` TXT value, the first alphabetically if there are several; otherwise the
first record name, alphabetically, that is not an ID; otherwise vendor or type plus the last part of the IP, such as
"Sonos speaker .31". IDs are names starting `RINCON_`, UUIDs, and runs of 12 or more hex digits. A leading `<hex>@`
is removed before sorting and checking. Raw names stay searchable.

**Service names** come from one lookup covering every type in `ServiceCatalog` ("Chromecast", "AirPlay", "File
sharing"). Unknown types show the type without `_` and `._tcp.local.` or `._udp.local.`.

**Live state** **(call)**, worked out when each snapshot is built and measured against that scan's time:

- **New:** first seen in the last 5 minutes, with a "NEW" label and a brief highlight. Devices found in the first
  three scans after startup are not new, because one scan often misses some.
- **Quiet:** not heard for 90 seconds, which at the current 32-second cycle means three missed scans. The row fades
  and shows "2m ago".
- **Gone:** removed once none of its records remain, 5 minutes after it was last heard, as today. An open panel
  stays, marked as no longer seen. If the address comes back, it counts as new and old query results are dropped.

The header shows "live", "scanning", or, if no scan has succeeded for 2 minutes, "scan stalled" with the time of the
last good one. A light timer drives the header only. While stalled, device states freeze, so a broken scanner does
not look like an empty network.

## Look

- Dark-first, following the system by default, with a remembered choice, applied before first paint so the wrong
  theme never flashes. One brand colour set through Fluent's theme service; the existing indigo `#4f46e5` is the
  starting point **(call)**.
- Each category has its own hue, shared by list and map. Colour is never the only signal.
- Names are the largest text in a row. Addresses, ports and tool output are monospaced.
- Motion only for arrivals, departures and scanning, and none under `prefers-reduced-motion`.
- Custom CSS uses Fluent's colour variables, so both themes work without separate rules.

## Constraints

- .NET 11, Blazor Interactive Server. `Microsoft.FluentUI.AspNetCore.Components` and its `.Icons` package, both
  5.1.0, the latest stable versions. Components has a `net11.0` build. Icons has only `net8.0`, built against Fluent
  4, but a test icon rendered correctly with Components 5.1.0 on .NET 11.
- The whole shell is interactive, so render mode moves from single pages to `Routes` and `HeadOutlet`. The Error
  page stays static, because it needs the HTTP request.
- No CDN requests once Bootstrap Icons is gone. Fluent's script contains `unpkg.com` references for SortableJS and
  IMask, so avoid sortable lists and masked inputs.
- Fully usable by keyboard and screen reader, including choosing a device and reading tool results: rows are real
  links and keep focus when the list updates; focus moves into the panel on open and back to the row on close; the
  covered list is inert on narrow screens; finished tools are announced politely; TXT explanations do not rely on
  hover.
- Builds with no warnings. The repository is public: no real network data in code, tests, docs or screenshots.

## Order of work

**Starting point:** the .NET 11 upgrade and modernization, which must be committed first. They touch many of the
same files and `main` is still on .NET 10 without them.

Each step leaves the app working.

1. Inventory, categories, names and live state, with tests. The test project gains a reference to the web app.
2. Fluent, the interactive shell and the list. Rows still open the old device page.
3. The panel: overview, services, query, parsed sections and tools. When it matches the old page, that page becomes
   the redirect.
4. Map.
5. Remaining pages, then remove Bootstrap, Bootstrap Icons, `modal-helper.js` and `tooltip-helper.js`. Update the
   README, whose web API section also lists `/api/devices` and `/api/icons` endpoints that do not exist.

Bootstrap stays loaded until step 5 for pages not yet moved, so the two stylesheets must be checked together.

## Testing

MSTest for category rules, naming, service names, new/quiet/gone timing (from records with set timestamps), startup
handling, record order not mattering, snapshots staying unchanged during a later scan, and a query receiving every
endpoint. A browser pass covers list, panel, deep links, tools, map, both themes, a narrow window, keyboard-only and
screen-reader use, and that a map left open does not keep drawing while nothing changes.

## Left to the builder

Component and file breakdown, exact colours and spacing, icon choices, map layout algorithm, panel widths, and how
the roughly 20 parsed-data sections share markup.
