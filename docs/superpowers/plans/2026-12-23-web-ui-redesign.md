# Web UI Redesign Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** One screen that shows the network live and debugs a selected device beside the list.

**Architecture:** `MdnsDiscoveryService` turns each scan into an immutable `NetworkInventory`; pure functions decide category, name and service names. Pages render that snapshot in a shared `DeviceWorkspace` (content left, `DevicePanel` right), selected by `?device=<ip>`. A per-circuit `DeviceSession` owns tool history and running queries.

**Tech Stack:** .NET 11, Blazor Interactive Server, Fluent UI Blazor 5.1.0 with Icons 5.1.0, MSTest, plain CSS and canvas.

**Spec:** `docs/superpowers/specs/2026-12-23-web-ui-redesign-design.md`

## Global Constraints

- No changes to `mDNSDiscovery.Core`, the CLI, parser behaviour or scan timing.
- No CDN requests; do not use Fluent sortable lists or masked inputs. No `FluentMultiSplitter`.
- 0 build warnings. No regions. MSTest. Only made-up devices and `192.0.2.x` / `192.168.1.x` / `2001:db8::` addresses.
- Colour is never the only signal; no motion under `prefers-reduced-motion`.
- Every step leaves the app working; Bootstrap goes only in Task 6.

## Review Focus

1. A device named with markup (`<b>TV</b>`) is shown as text in rows, panel and canvas tooltip (Task 5 removes `innerHTML`).
2. An IPv6 address survives selection, refresh and old-link redirect (Task 4).
3. A device leaves while its panel is open: the panel stays and says so (Task 4).
4. A record with no endpoints still appears, without services (Task 1).
5. A tool finishes after another device was selected: its result is under the first device (Task 3).

## Files

- `Services/Inventory/NetworkInventory.cs`: snapshot records and `DeviceCategory`.
- `Services/Inventory/DeviceClassifier.cs`: category, name, vendor, type. `ServiceNames.cs`: friendly names.
- `Services/Inventory/InventoryBuilder.cs`: first-seen tracking, new/quiet, snapshot building.
- `Services/DeviceSession.cs`: scoped tool history and queries. `Services/DiagnosticTool.cs`: the tools and shared port list.
- `Services/DeviceSelection.cs`: selection URLs and old-link parsing.
- `Components/Devices/`: `DeviceWorkspace`, `DevicePanel`, `PanelOverview`, `PanelServices`, `PanelTools`, `DeviceList`, `DeviceRow`, `ScanStatus`, `CategoryIcon`.
- `Components/Layout/`: `MainLayout` becomes the rail; `ThemeSwitch`. `NavMenu` goes.
- `wwwroot/app.css` rewritten in Fluent variables; `wwwroot/js/network-map.js` rewritten; `wwwroot/js/focus.js`.

---

### Task 1: Inventory

**Produces:**
- `enum DeviceCategory { Media, Printers, Storage, SmartHome, ComputersAndPhones, Other }`
- `record InventoryService(string RecordName, string ServiceType, string FriendlyName, int Port, IReadOnlyDictionary<string,string> Properties, DateTime LastSeen)`
- `record InventoryDevice(...)` with `IPAddress, Name, Category, Vendor, DeviceType, RawNames, Services, FirstSeen, LastSeen, IsNew, IsQuiet, SearchText`, `string CacheKey` (`ip|FirstSeen.Ticks`, so a returning address never reuses old results) and `DeviceInfo ToDeviceInfo()`
- `record NetworkInventory(IReadOnlyList<InventoryDevice> Devices, DateTime ScannedAt, int ScanCount)` with `Empty`, `Find(string ip)`, `ServiceCount`
- `InventoryBuilder.Build(IEnumerable<DeviceInfo> records, DateTime scannedAt)`
- `DeviceClassifier.GetCategory/GetName/GetVendor/GetDeviceType`, `ServiceNames.Friendly(string)`
- `MdnsDiscoveryService.Inventory` (volatile), set before `DevicesChanged` is raised

- [x] Add a web app reference to the test project. Write failing tests in `tests/mDNSDiscovery.Tests/Inventory/`:
  every category row in the spec, including Mac and Apple TV with identical services and a device reporting both; names
  (`fn`, hex prefix, `RINCON_`, UUID, 12+ hex digits, fallback ending `.31`); friendly names for every
  `ServiceCatalog.Default` entry and an unknown `_udp` type; new under 5 minutes and not for the first three scans; quiet
  at 90 seconds; a returning IP is new with a new `CacheKey`; reversed input gives an equal result; mutating a record
  after `Build` leaves the snapshot alone; `ToDeviceInfo()` carries every endpoint; a record with no endpoints appears.
- [x] Run `dotnet test`; expect failures. Implement. Run again; expect all passing. Commit.

### Task 2: Fluent shell and list

**Consumes:** Task 1. **Produces:** `DeviceList` with `Inventory`, `SelectedIp`, `Href` (`Func<InventoryDevice,string>`); `ScanStatus`; rail layout; theme script.

- [x] Add both packages, `AddFluentUIComponents()`, `<FluentProviders />`, the Fluent stylesheet. Make `Routes` and
  `HeadOutlet` Interactive Server through `HttpContext.AcceptsInteractiveRouting()`; mark `Error` with
  `[ExcludeFromInteractiveRouting]`; remove per-page render modes.
- [x] Head script sets `color-scheme` from `localStorage["fluentui-blazor:theme-settings"]` or the system before paint;
  brand `#4f46e5` through `data-theme-color`; `ThemeSwitch` uses `IThemeService`.
- [x] Build the rail and list as specified: groups with counts, chips, search, filter menu, clear all, "showing 4 of 15".
  Rows still link to the old device page.
- [x] Check in a browser: old pages still usable with both stylesheets, both themes, no console errors. Commit.

### Task 3: Tools and queries per circuit

**Produces:** `DiagnosticTool.All`, `DiagnosticTool.CommonPorts` (the endpoint's 19 ports, now used by both);
`DeviceSession` (scoped) with `RunToolAsync(InventoryDevice, DiagnosticTool)`, `QueryAsync(InventoryDevice)`,
`GetExtendedInfo`, `IsQuerying`, `Runs(string cacheKey)`, `event Action? Changed`.

- [x] Failing tests: a run finishing after others is stored under its own device; newest first; a failing tool records an
  error; the query receives every endpoint; a second query on the same device while one runs is ignored.
- [x] Implement, switch the endpoint to `CommonPorts`, run tests, commit.

### Task 4: Panel

**Consumes:** Tasks 1 and 3. **Produces:** `DeviceSelection.TryParseLegacyId(string, out string ip)`; `DeviceWorkspace` with `Device`, `ChildContent`.

- [x] Failing tests for `TryParseLegacyId`: `Living_Room_TV_192.0.2.20`, an IPv6 id, and a non-address suffix (false).
- [x] Build `DeviceWorkspace` and the three tabs. Restyle the parsed sections by script: own class names, no icon fonts.
- [x] Focus the panel heading on open and the row on close. Below 768px hide the list with CSS `display: none`, which also
  removes it from keyboard and screen reader order. Announce finished tools politely.
- [x] Replace the old device page with the redirect. Delete `DiagnosticModal`, `modal-helper.js`, `tooltip-helper.js`.
- [x] Browser check: deep link, back and forward, gone device, tools, query. Commit.

### Task 5: Map

- [x] Rewrite `network-map.js` as `create(canvas, tooltip, dotnet)` returning `update(data)`, `select(id)`, `fit()`,
  `dispose()`. Draw on request only; keep camera and existing positions on update; tooltip through `textContent`; colours
  from CSS variables. Click calls back into .NET, which sets `?device=`.
- [x] Rebuild the page in `DeviceWorkspace` with totals line, subnet switch, device list and subnet table.
- [x] Browser check: positions and zoom survive an update; no frames while idle; none after leaving. Commit.

### Task 6: Remaining pages and cleanup

- [x] Restyle Properties, About, Error, Not found, Reconnect. Remove Bootstrap, Bootstrap Icons, unused CSS,
  `GetDevices()`, `DeviceIconHelper.GetDeviceIcon`. Update README and About.
- [x] `git grep` finds no `bi bi-`, `data-bs-`, `--bs-`, `bootstrap` or `cdn.` outside history docs.
- [x] Full Release build with 0 warnings, all tests, browser pass from the spec, independent review of the branch. Commit.
