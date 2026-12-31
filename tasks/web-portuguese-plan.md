# Add Portuguese (pt-BR) to Fargo.Web, user-selectable

A self-contained execution plan. It captures the repo state as of writing so a
fresh context can act without re-scanning. Verify the "current state" snapshot
is still accurate before starting (`git pull` first).

## The one gating fact

The localization **engine is already built and in use** — `IStringLocalizer`
everywhere (156 call sites), 20 neutral `Resources/*.resx` files (1,611 keys),
a culture cookie + `/culture/set` endpoint, `RequestLocalization` wired in
`Program.cs`, and a `ResourceTests` suite that guards resource parity. English
is the only shipped language.

So this task is **not** new infrastructure. It is three things:

1. Register `pt-BR` as a shipped culture (one line).
2. Translate the 1,611 keys into `pt-BR` satellite `.resx` files (the real
   cost).
3. Add a user-facing language switcher (none exists today; only the endpoint).

Everything else — culture resolution, the cookie, the `lang` attribute,
invariant-vs-display formatting — already works.

---

## Current state snapshot (verify before starting)

- **Culture registry:** `src/Fargo.Web/Localization/Cultures.cs`
  - `Default = "en"`, `Pseudo = "qps-Ploc"`, `Shipped = [Default]`.
  - `Supported(bool development)` returns `Shipped` in production and
    `[..Shipped, Pseudo]` in Development.
- **Startup wiring:** `src/Fargo.Web/Program.cs`
  - `AddLocalization()` (line ~30), `RequestLocalizationOptions` built from
    `Cultures.Supported(env.IsDevelopment())` with `AddSupportedUICultures`
    (~39–45), `app.UseRequestLocalization()` (~163), `app.MapCultureEndpoints()`
    (~175).
- **Switch endpoint:** `Localization/CultureEndpoints.cs` — `GET /culture/set?
  culture={c}&redirectUri={local}` validates against `SupportedUICultures`,
  writes the culture cookie (1 year, essential, `SameSite=Lax`, `Secure`), then
  `LocalRedirect`. Resolution order is cookie → `Accept-Language` → `en`.
  Blazor Server fixes the culture per circuit, so switching **requires a full
  page reload** (not an in-circuit state change like the theme).
- **Resources:** `src/Fargo.Web/Resources/` — 20 neutral files, **1,611 keys**:
  ApiErrorText(164), ArticleText(197), ItemText(262), UserText(205),
  PartitionText(121), PermissionText(100), ServiceAccountText(95), EventsText(60),
  ReferenceText(63), ValidationText(50), LayoutText(52), AuditText(48),
  AccountText(45), ChatText(45), PageText(26), EntitiesText(24), SystemText(18),
  CommonText(19), PreferencesText(10), HistoryText(7). **No satellite `.resx`
  exist yet.**
- **Plurals / help / validation conventions:** plural keys `_One`/`_Other` via
  `LocalizerExtensions.Plural`; help via `HelpTopic.Localized<T>(key, n)` reading
  `Help_{Key}_Title` / `Help_{Key}_P{n}`; validation via
  `ErrorMessageResourceType = typeof(ValidationText)` whose keys live in
  `ValidationText.resx` with static props in `ValidationText.cs`.
- **Settings home:** `Components/Pages/Preferences.razor` (`/account/preferences`,
  `AccountLayout`, `[Authorize]`) already has an **Appearance** section (theme
  radio group bound to `ThemeState`) and injects `IStringLocalizer<PreferencesText>`.
  This is where the language selector goes.
- **Tests:** `tests/Fargo.Web.Tests/ResourceTests.cs`
  - `EveryEntry_ShouldHaveText` — no empty neutral values.
  - `EveryCulture_ShouldKeepTheKeysAndPlaceholdersOfTheNeutralFile` — **for each
    satellite, every key exists in neutral and its `{placeholders}` match**.
    (Note: it does **not** check completeness — a key missing from `pt-BR` falls
    back to English silently and passes. See Phase 4.)
  - `EveryApiErrorCode_ShouldHaveAMessage`, `EveryResourceMarker_ShouldResolve`.
- **No switcher UI:** nothing links to `/culture/set` outside the endpoint.

---

## Decisions to make up front

- **`pt-BR` vs neutral `pt`.** Recommend **`pt-BR`** (Havan is Brazilian;
  pt-BR number/date formatting — `1.234,56`, `dd/MM/yyyy` — is what users expect).
  A neutral `pt` would also serve pt-PT via fallback but formats differently;
  not worth it for one audience. The satellite files are named
  `*.pt-BR.resx`; add `"pt-BR"` to `Shipped`.
- **Translation source.** 1,611 keys. Decide: professional/human translation,
  or machine translation **with a native-speaker review pass**. Either way a
  single reviewer must own terminology consistency (one glossary: partition =
  "partição", article = "artigo", item = "item", stock = "estoque", etc.).
- **First-visit default.** With `pt-BR` shipped, a Brazilian browser's
  `Accept-Language` already selects it automatically. The switcher is for
  overriding that choice.

---

## Phase 1 — Register the culture

- In `Cultures.cs`, change `Shipped` to `[Default, "pt-BR"]`. Nothing else in
  startup changes: `Program.cs` and `/culture/set` read `Supported(...)`.
- Build and run; confirm `GET /culture/set?culture=pt-BR&redirectUri=/` sets the
  cookie (it will, since `pt-BR` is now a supported UI culture). At this point
  the app runs in pt-BR but shows English text (no satellites yet) — expected.

## Phase 2 — Translate the resources (the real work)

Create one `Resources/<Name>.pt-BR.resx` per neutral file. Rules (enforced or
implied by `ResourceTests` and the skill):

- **Same keys, same `{placeholders}`.** Never rename a key; never drop or add a
  `{0}`/`{name}` placeholder — `ResourceTests` fails otherwise. Translate only
  the `<value>`.
- **Whole sentences**, not fragments joined in code. Keep plural pairs
  `_One`/`_Other` both translated (pt-BR plural rules match en: 1 vs other).
- **`ValidationText.pt-BR.resx`**: translate values; **do not touch
  `ValidationText.cs`** (the static props point at the resx by name).
- **`ApiErrorText.pt-BR.resx`**: translate all 164; keep `{name}`-style
  placeholders that `ApiErrors` fills from the API `parameters`, plus the
  `Status_{n}` and `Generic` fallbacks.
- **Help topics**: translate `Help_{Key}_Title` and `Help_{Key}_P{n}` the same
  way; keep them aligned with `docs/concepts` in plain pt-BR.
- Suggested order by visibility and size: Layout, Common, Page, Preferences,
  Reference, Entities → Article, Item, Partition, User → Permission,
  ServiceAccount, Events, Audit, History, Chat, Account, System → Validation →
  ApiError. Commit per file or per cluster so review is reviewable.

Tip: generate each satellite as a copy of the neutral file (same keys) and fill
the values, so no key is missed.

## Phase 3 — The language switcher (user sets the language)

Add a **Language** section to `Preferences.razor`, mirroring the Appearance
section. Because the culture is per-circuit, this cannot use an in-circuit
`State` like the theme — it must reload through the endpoint.

- Inject `NavigationManager` and `IOptions<RequestLocalizationOptions>` (or read
  `Cultures.Supported(env)` via an injected flag) to list the offered cultures,
  so Development still shows `qps-Ploc`.
- Render the current culture (`CultureInfo.CurrentUICulture.Name`) as selected.
  On change, navigate full-reload to the endpoint, returning to this page:
  `Navigation.NavigateTo($"/culture/set?culture={c}&redirectUri=/account/preferences", forceLoad: true)`.
- Use a `FluentRadioGroup` (like Appearance) or `FluentSelect`; label each option
  with its **endonym** ("English", "Português (Brasil)"). No flags (ambiguous,
  and chromatic — against the grayscale rule).
- Add the new keys to **both** `PreferencesText.resx` and its pt-BR satellite:
  `Preferences_Language_Section`, `Preferences_Language_Label`,
  `Language_English`, `Language_Portuguese_BR` (and a Help topic
  `PreferencesHelp.Language` if the section gets a `SectionHeader` help button).
- Follow the skill's component rules: `aria-label`, no fixed widths (pt-BR runs
  ~30% longer), `Color.Neutral` icons only.

Optional (decide with the team): also expose a compact switcher on the
**anonymous shell** (login / `EmptyLayout`), so the language can be chosen before
sign-in. The cookie already works anonymously; `Accept-Language` covers the
first visit, so this is a nicety, not required.

## Phase 4 — Formatting and completeness

- **Completeness guard.** `ResourceTests` checks placeholder parity but not that
  a shipped culture translates *every* key. Add a test (or extend the existing
  one) asserting that each **shipped, non-pseudo** culture has a value for every
  neutral key, so untranslated English cannot leak silently. Pseudo stays exempt.
- **Formatting.** Values sent to the API stay `InvariantCulture`; values shown to
  people follow the current culture (already the convention). Spot-check that
  dates/numbers render pt-BR (`dd/MM/yyyy`, `1.234,56`) and that measures from
  the API ("2.5 kg") and unit tokens are **unchanged** (they are invariant text).
- **Layout.** Walk the busy screens (Articles, Items create wizard, Partition
  tree, data grids, dialog actions) in pt-BR for truncation/wrapping; fix with
  spacing, not fixed widths.
- `App.razor` already sets `lang` from the UI culture — confirm it reads `pt-BR`.

## Phase 5 — Validation

- `dotnet build src/Fargo.Web` clean, no new warnings.
- `dotnet test tests/Fargo.Web.Tests` green — especially
  `EveryCulture_ShouldKeepTheKeysAndPlaceholdersOfTheNeutralFile` and the new
  completeness test.
- Manual smoke: switch to Português on `/account/preferences`, confirm the page
  reloads translated and the cookie persists across sessions; switch back;
  confirm a fresh browser with `Accept-Language: pt-BR` defaults to pt-BR; in
  Development confirm `qps-Ploc` still appears in the switcher and surfaces any
  untranslated text.
- Grayscale checklist (skill): the switcher adds no chromatic color.

## Sequencing & rollback

- Feasible as one branch. If the translation is staged, Phase 1 + the switcher
  (Phase 3) can ship first with pt-BR partially translated — fallback shows
  English for missing keys — but only enable the completeness test once pt-BR is
  complete, or scope it to translated files.
- Rollback = remove `"pt-BR"` from `Shipped` (the switcher stops offering it and
  the cookie falls back to `en`); the satellite files can stay harmlessly.

## Out of scope

- Any language other than pt-BR (the same steps repeat per language: one
  `Shipped` entry + one satellite set).
- Translating `Fargo.Client`, the REST API, or backend/API error *detail* text —
  the web layer words API errors from `ApiErrorText`; the API itself is not
  localized here.
- Server-side/email/report localization outside Fargo.Web.

## Effort

Phase 1 and 3 are hours. Phase 2 (translating 1,611 keys with a consistent
glossary and a review pass) is the real cost and the critical path; the
`ResourceTests` parity guard keeps it honest as it lands.
