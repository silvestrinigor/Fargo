---
name: fargo-web
description: Implements and changes screens, components and layout in src/Fargo.Web (Blazor Server) using Fluent UI Blazor v4 and a strictly grayscale design system. Use when creating pages, forms, tables, dialogs, navigation or styles in Fargo.Web.
---

# Fargo.Web: implementation with Fluent UI, grayscale

## Project context

- `src/Fargo.Web`: Blazor Web App, .NET 10, global **InteractiveServer** routing, nullable enabled.
- UI: `Microsoft.FluentUI.AspNetCore.Components` and `...Components.Icons` (v4.x, FAST-based). Do not mix with Bootstrap, MudBlazor or Radzen.
- Data: always through the typed `Fargo.Client` (`AddFargo`). Never use a raw `HttpClient` or reach into `Fargo.Infrastructure`.
  - Calls made for a signed-in user go through `CurrentUserApi.GetClientAsync()`, which sends and refreshes that session's tokens. Do not inject `FargoApiClient` for them: it is process-wide and only suits the anonymous login call.
  - Wrap the client in a scoped service (see `Articles/ArticleService`) that returns small view models, so generated nullable types and numeric enums stop there.
  - Offer an option only if `UserAccessService` (`GET /v1/identity/access`) says the user has its permission; the API still enforces it. Permission numbers are in `FargoPermissions`.
  - Who the signed-in user is comes from `AccountService` (`GET /v1/identity/me`), which needs no permission and ignores partition access, unlike `GET /v1/users/{guid}`. The account page (`/account/settings`, opened from the user name in the header) shows it and changes the password; a password change revokes the session, so the page signs the user out afterwards. An expired password blocks the sign-in (`Identity.PasswordChangeRequired`): the login page sends the user to `/change-password`, an anonymous page with no session that renews it through `PasswordRenewalService` and returns to the login.
  - Catch `FargoApiException` in the page. When `CurrentUserApi.IsSessionExpired(ex)` is true, redirect to `/login?error=expired`.
- Authentication: `Fargo.Web.Auth` cookie + `TokenSessionStore` (scoped). Pages are protected by default; use `@attribute [AllowAnonymous]` only on login/error pages.
- Existing structure:
  - `Components/Layout/`: `MainLayout` (header and navigation rail), `AccountLayout` (header only, for the account pages), `EmptyLayout` (no shell), `AppHeader` (shared by the first two; "Fargo" links to `/`), `NavMenu`, `AppTheme.cs`
  - `Components/Pages/`: one page per route (`Home`, `Login`, `Error`, `NotFound`)
  - `wwwroot/app.css`: global styles and tokens. Component CSS goes in `Component.razor.css`.
  - `Components/_Imports.razor` already imports Fluent UI and the `RegularIcons` and `FilledIcons` aliases.

Before creating something, read a similar component (`Login.razor`, `MainLayout.razor`) and follow its pattern.

## Design system: grayscale

Rule: **no chromatic color**. Only neutral grays, from near-black to near-white. Never use pure `#000000` or `#FFFFFF` for large surfaces: the content area is dark gray, not black, and the header is a mid gray, not white. Hierarchy comes from layered gray surfaces, borders, font weight, size and spacing, not from color.

### Layering (dark theme, the default)

From back to front: content `#1F1F1F` < nav/cards `#2A2A2A` < raised cards `#333333`. The header sits at `#131313`, darker than the content, with a 1px border. The app has no footer: the content and the navigation rail run to the bottom of the screen. Keep at least ~8 lightness steps between neighboring layers so the structure reads without color.

### Palette (tokens)

| Token | Dark | Light | Use |
|---|---|---|---|
| `--fargo-bg` | `#1F1F1F` | `#F2F2F2` | content background |
| `--fargo-surface` | `#2A2A2A` | `#FAFAFA` | nav, panels, cards |
| `--fargo-surface-raised` | `#333333` | `#FFFFFF` | `FluentCard`, popovers |
| `--fargo-header-bg` | `#131313` | `#DADADA` | header |
| `--fargo-border` | `#4A4A4A` | `#CFCFCF` | borders and dividers |
| `--fargo-text` | `#EDEDED` | `#1A1A1A` | primary text |
| `--fargo-text-muted` | `#A8A8A8` | `#5C5C5C` | secondary text |
| `--fargo-text-strong` | `#FAFAFA` | `#000000` | brand name and user name in the header |
| `--fargo-inverse-bg` | `#D6D6D6` | `#2E2E2E` | primary button, selected item |
| `--fargo-inverse-bg-hover` | `#BDBDBD` | `#4A4A4A` | primary button hover/active |
| `--fargo-inverse-text` | `#1A1A1A` | `#F5F5F5` | text on `inverse-bg` |

Minimum contrast: 4.5:1 for text, 3:1 for control borders.
### State and feedback without color

Error, success and warning **do not use red/green/yellow**. Tell them apart by icon, text and border style:

- Error: `ErrorCircle` icon, solid 2px border, text prefixed ("Error:" when useful).
- Warning: `Warning` icon, dashed border.
- Success: `CheckmarkCircle` icon, thin border.
- Info: `Info` icon, no emphasis.

Never convey state by color alone or by icon alone; always include text.

### Applying the theme

1. In `MainLayout.razor`, keep `FluentDesignTheme` and switch the accent to a neutral one. In `AppTheme.cs`:
   ```csharp
   public const string AccentColor = "#000000";
   ```
   Update the `<summary>` ("Accent color of the UI: pure black, the monochrome theme."). Remove every reference to the violet `#512BD4`.
2. The Fluent header paints itself with the accent fill, which is a light gray here, so override it explicitly: `html body .app-header { background: var(--fargo-header-bg) !important; }`. Give the nav rail `--fargo-surface`. The header is a near-black gray, darker than the content. Header text (`.app-title`, `.app-user`) uses `--fargo-text-strong` with full opacity. Never set `opacity` on the header: it also fades the background and border. Do the same override for any other Fluent component that picks up the accent as a background.
3. `Mode`: `Dark` or `Light` (and `System` if there is a switcher). Keep `StorageName="fargo-theme"`.
4. In `wwwroot/app.css`, define the `--fargo-*` tokens per theme and map them onto the Fluent tokens so components inherit the grays (`--accent-fill-*` to `--fargo-inverse-bg*`, `--neutral-layer-*` to the surfaces, `--neutral-stroke-*` to `--fargo-border`):
   The current implementation is the top block of `wwwroot/app.css`; copy its token names and values, do not invent new ones.

   Fluent UI v4 sets its tokens at runtime (FAST design tokens). If an override above has no effect, raise the specificity (for example `html body`) before resorting to `!important`. **Verify in the browser in both modes.** Confirm the `data-theme` attribute against what `FluentDesignTheme` actually renders, and adjust the selector if it differs.
5. Replace the hardcoded colors in `app.css`: the violet gradient in `.login-page`, `#e50000` in `.invalid`/`.validation-message`, `#26b050` in `.valid.modified`, and `lightyellow`/`#b32121` in `#blazor-error-ui` and `.blazor-error-boundary`. Use the `--fargo-*` tokens and the state patterns above.

### Style rules

- Never use hex, `rgb()` or named colors in `.razor` or `.razor.css` outside the `--fargo-*` / `--neutral-*` tokens.
- No colored gradients, colored shadows or colored illustrations. Shadows only in black with low opacity, and only on floating elements (dialog, popover).
- Border radius: use the Fluent default (`--control-corner-radius`). Do not mix radii.
- Spacing in multiples of 4px. Use `FluentStack` with `HorizontalGap`/`VerticalGap` instead of loose margins.
- Typography: the Fluent font (`--body-font`). Headings use weight (600) and size, not color.
- Icons: monochrome. Use `Color.Neutral` (not `Color.Fill`, which follows the layer background and can vanish). Do **not** use `Color.Accent`, `Color.Error`, `Color.Success` or `Color.Warning`.
- Visible focus on every interactive control (2px outline with `--focus-stroke-outer`).
- Information buttons are quiet: a muted icon with no frame, brighter with a light round background on hover or while open, and a 1px `--fargo-focus` ring on `:focus-visible` only (`Shared/InfoButton`).

## Components: what to use

| Need | Component |
|---|---|
| Layout / shell | `FluentLayout`, `FluentHeader`, `FluentBodyContent`, `FluentStack`, `FluentGrid` |
| Navigation | `FluentNavMenu`, `FluentNavLink`, `FluentNavGroup`, `FluentBreadcrumb` |
| Primary action | `FluentButton Appearance="Appearance.Accent"` (renders black/white through the theme) |
| Secondary action | `Appearance.Outline`; tertiary `Appearance.Stealth` |
| Destructive action | `Appearance.Outline` + `Delete` icon + confirmation dialog. No red. |
| Forms | `EditForm` + `DataAnnotationsValidator`, `FluentTextField`, `FluentTextArea`, `FluentSelect`, `FluentCheckbox`, `FluentSwitch`, `FluentDatePicker`, `FluentNumberField` |
| Tables | `FluentDataGrid<T>` (with `Virtualize` or `Pagination` for large lists) |
| Surfaces | `FluentCard` |
| Feedback | `FluentMessageBar` (inline), `IToastService` (transient), `IDialogService` (confirmations) |
| Loading | `FluentProgressRing` / `FluentSkeleton` |

The providers (`FluentToastProvider`, `FluentDialogProvider`, `FluentTooltipProvider`, `FluentMessageBarProvider`, `FluentMenuProvider`) are already in `MainLayout` and `AccountLayout`. Do not duplicate them.

For icons, use the aliases already imported: `new RegularIcons.Size20.Home()` (outline, default) and `FilledIcons` for active/selected state. Sizes 16, 20, 24 and 32. Confirm the icon exists in the package before using it; a nonexistent name breaks the build.

## How to create a page

1. Create `Components/Pages/<Name>.razor` with `@page "/route"`. The default layout is `MainLayout`; use `@layout AccountLayout` for pages about the user rather than the data (account settings), and `@layout EmptyLayout` only for screens without the shell (login, renewing an expired password).
2. Do not put `@rendermode` on pages. The app uses global interactive routing (`App.razor`), so the router and layout stay alive between pages and moving between routes of one page only updates its parameters. A page that needs the HTTP request (`HttpContext`) opts out with `@attribute [ExcludeFromInteractiveRouting]`. Pages are prerendered once: skip API calls when `!RendererInfo.IsInteractive` and show a spinner, or the API is called twice. Links to HTTP endpoints that are not pages (`/account/signout`) use `NavigateTo(..., forceLoad: true)`.
3. Set `<PageTitle>Title - Fargo</PageTitle>`.
4. Inject `Fargo.Client` services with `@inject`. Do async calls in `OnInitializedAsync`; render the loading, empty and error states explicitly.
5. Page-specific styles go in `<Name>.razor.css`; reusable ones in `wwwroot/app.css`.
6. Add the entry to `NavMenu.razor` with `FluentNavLink` and a `RegularIcons.Size20.*` icon (no `IconColor="Color.Accent"`; keep the default icon color).
7. For actions that change data: wrap the client call in `try/catch`, show a `FluentMessageBar` or toast, and disable the button with `Loading`/`Disabled` during the call (the `Login.razor` pattern).

UI text in English for now, written to be translatable (see Languages). Code, names and comments in English.

## Showing related entities

- **Show names, not GUIDs.** Partitions, articles, users, groups and any other referenced entity are shown by name, with no GUID tooltip.
- Avoid showing GUIDs: show names, or the restricted text when there is no name. The one exception is an entity's own identifier in its details, written upper case with `Identifiers.Display(guid)`. URLs and API requests keep the lower-case form.
- **References the user cannot see.** Every reference has a `ReferenceState` (Loading, Available, Restricted, NoPermission, Unavailable) and is shown with `Shared/EntityReference` (partitions through `PartitionName`). A restricted one shows a lock and "Restricted article/partition" with an information button: never a link, never its GUID. Do not hide it either, so a kit still shows how many components it has; add a summary such as "1 of 3 components is restricted" (`ReferenceHelp.RestrictedSummary`). The API answers "no access" and "deleted" with the same 404 on purpose; do not try to tell them apart. A partition outside `UserAccess.Partitions` cannot be removed in a form, since the API would refuse the save.
- Read names with `Common/NameResolver` (scoped, cached per circuit, failures are not cached). Add a method there for a new entity kind rather than calling the API from the component.
- **Hierarchies as a tree.** Partitions show as a tree (`Partitions/PartitionTree`, rendered with `FluentTreeView` in `PartitionTreePane`): every visible partition is loaded once, a partition whose parent the user cannot see is a root, and the search filters in the browser and keeps the path to each match open. A parent picker leaves out the partition and its descendants, and shows each option's path.
- **After changing partitions**, clear what the web app keeps: `NameResolver.ForgetPartition` after a rename, move or delete, and `UserAccessService.InvalidateAsync` after a create, move or delete, since the cached access lists the partitions the user can reach (`PartitionService` does both).
- While a name loads, show `Loading...`. `NameResolver` returns a `ResolvedName` (state and name) per GUID and decides partitions from the user's access without a request.
- Show the main entity first and load names, stock and other secondary data in parallel afterwards, each updating its own section when it arrives (see `Articles.razor`). One failing part never hides the others.
- Each entity kind has its own icon before its name: partitions use `Components/Shared/PartitionName` (`Globe`), articles use `ArticleTypeIcon` (by type). Reuse these components instead of repeating the markup.
- Link a referenced entity to its page when that page exists (`<a href="/articles/{guid}">`).

## Topics (tabs)

- The details of an entity are split into topics with `FluentTabs`, for articles: General, Partitions, Physical, Stock (`Articles/ArticleTabs`). The edit form uses the same topics, without the read-only ones (Stock).
- The page owns the selected topic and keeps it when the user moves to another entity and between view and edit.
- **One request per save.** Each edit topic maps to one endpoint, so a save never mixes changes (for articles: General and Physical go to `PATCH`, Partitions to `PUT .../partitions`). An action with its own endpoint, such as activating or deactivating, is a button in the details header with its own confirmation, not a field of the edit form.
- A save covers one topic: it sends only the changes of the open topic (`ArticleChangesBuilder.Build(original, edited, topic)`). While the open topic has changes, the other topics are disabled with a hint to save or cancel first.
- In the edit form, a topic with validation errors says so in its label, and a refused save opens the first topic with errors.

## Information buttons

- Important parts of a page (each section, each list) have an information button that explains the concept behind it: `<SectionHeader Title="..." Help="..." />` for a section, or `<InfoButton Topic="..." />` next to any other title. It opens a `FluentPopover` with a few short paragraphs.
- The texts live in one static class per feature (`Articles/ArticleHelp`) as `HelpTopic` values, shared by the view and the edit form. Keep them in line with `docs/concepts`, in plain language, a few sentences each, and explain what the user can do there (an edit topic can have its own text, such as `PartitionsEdit`).

## Creating entities

- The "New" button at the bottom left of the navigation rail (`Layout/CreateMenu`) opens one large create dialog (`Layout/CreateEntityDialog`, via `IDialogService.ShowDialogAsync`). The flow is two steps: choose the entity (option tiles, shown even when there is only one), then its form, rendered with `DynamicComponent`, with a Back button to the first step. After the create the dialog closes and opens the new entity's page.
- The options come from `Common/CreateOptions`: label, description, icon, required permission and the form component. The button is hidden when the user may create nothing. Adding an entity is adding an entry and its form component; the button and the dialog do not change.
- A form component takes a `CreateSession` parameter named `Session`: it keeps `Session.HasInput` up to date, calls `Session.Created(route)` after a create (the dialog closes and the opener navigates there) and `Session.Cancel()` to close. The dialog asks before closing with input, also for the X and Esc (`ValidateDialogAsync`).
- To open the dialog on one entity's form with values filled in, use `Layout/CreateDialogLauncher.OpenAsync(options, start, formParameters)`; "New child partition" passes `ParentGuid`. The form takes those values as extra parameters.
- **Create with the essentials only.** The create form asks for what identifies the entity and what cannot be changed later (articles: the type, name, external id, what the type is built from, the tracking mode for a default article, optional partitions), in one scrolling form without topics. The type is chosen at the top of the same form (articles: Default, Variation, Pack, Kit, Container) and the sections below follow it; changing the type keeps the shared fields and drops the type-specific ones. Rules that span fields live in the model as `IValidatableObject`. Pick related entities with a search picker that leaves out what the API would refuse (`ArticlePicker` skips inactive articles). Everything else, color included, is set afterwards with Edit; say so in a hint.
- **Creating is a wizard.** After the entity is chosen, its form goes step by step: the kind first (articles: the type), then the steps that kind needs (articles: `Articles/ArticleCreateSteps`, for example Type, Source, Details, Partitions for a variation), with a numbered trail on top and Back / Next / Create at the bottom. Next validates only the open step (`ArticleCreateSteps.Fields`); Create validates all and opens the first step with an error. Choosing related entities is a step with a paginated, searchable list (`ArticleSelectList`, single or multiple) that shows unusable entries disabled with the reason (inactive, tracked differently).
- The fields scroll inside a bounded area (`max-height` derived from the dialog height in `CreateMenu`), so the actions never leave the dialog.
- After a create, the form calls `CreatedEntities.NotifyAsync(kind, guid)`, so an open page of that entity refreshes its list and confirms "... created." once it shows the new entity.- Dialog layout: the dialog body is a grid row, so give it `min-height: 0; overflow: hidden; display: flex; flex-direction: column` (`DialogBodyStyle`) and let the content fill it with `flex: 1; min-height: 0`. Only the fields area scrolls; the actions bar stays at the bottom outside it, not sticky.
- Create endpoints take no idempotency key: disable the Create button while the request runs.
- Reuse the shared pieces: `Shared/PartitionPicker` for partitions, `Common/ServerValidation.Apply` for API field errors, `Shared/ColorPicker` and `Shared/ColorValue` for colors.
- **Colors of an entity are the one exception to grayscale.** A color is entity data, so it shows as a small swatch with its `#RRGGBB` code, and it is picked with the browser color selector (`<input type="color">`) or typed. The UI around it stays grayscale.

## Editing an entity

Follow the article edit (`Components/Articles/ArticleEditForm.razor`, `Articles/ArticleEditModel.cs`):

- Edit in place: an "Edit" button in the details pane swaps it for the form, so the list and search stay. Show the button only when the user has at least one of the edit permissions, and inside the form show each part only with its own permission.
- The form binds an edit model with `DataAnnotations` that mirror the API limits. Keep a copy of the starting values and build the requests by comparing them (`ArticleChangesBuilder`): send only changed fields, and set the `Remove*` flag for a cleared optional field, since `null` means "unchanged".
- When the save spans several endpoints, send them in a fixed order and stop at the first failure. Tell the user which parts were saved and which was not, keep the form open, and make the saved parts the new starting point so a retry sends only what is missing.
- Show API validation errors on the matching field when the error names one, otherwise at the top of the form.
- Guard unsaved changes with `NavigationLock`: `OnBeforeInternalNavigation` asks with `IDialogService.ShowConfirmationAsync` and `ConfirmExternalNavigation` covers closing the tab. Cancel asks too when there are changes.
- After a save, reload the details, update the list row in place, forget cached names of the entity (`NameResolver`), and confirm with a short `StatusMessage`. Do not use Fluent toasts: their icons are colored.
- Enter durations in the unit people think in (days for shelf life) and convert to the API format in one place (`Measures`).

## Languages (localization)

English is the default and today the only language (plan: `tasks/web_localization_plan.md`). Every screen is written so it can be translated without code changes:

- **All user-facing text is in `Resources/*.resx`**, read with `IStringLocalizer<T>` (`@inject IStringLocalizer<ArticleText> L`, then `L["Key"]`). The marker types in `Resources/ResourceTypes.cs` are `CommonText`, `LayoutText`, `PageText`, `ArticleText`, `ReferenceText` and `ApiErrorText`; add a new `<Area>Text` marker plus `.resx` for a new feature. Keys are `Area_Element_Meaning`, never the English text.
- **Whole sentences with placeholders** (`"Restricted components: {0} of {1}."`), never fragments joined in code or English-grammar tricks. Plurals are separate keys `_One` / `_Other`, chosen with `L.Plural(...)` (`Localization/LocalizerExtensions.cs`).
- **Help texts** are `HelpTopic.Localized<TResource>(key, paragraphs)`, reading `Help_{Key}_Title` and `Help_{Key}_P{n}`.
- **Validation messages** use `ErrorMessageResourceType = typeof(ValidationText)` with a property name of `Resources/ValidationText.cs`; add the key to `ValidationText.resx` and the static property.
- **API errors** are worded by `ApiErrors` (`Common/ApiErrors.cs`, scoped service): `Message(exception)` and `FieldErrors(exception)`. It uses `ApiError_{code with _}` from `ApiErrorText.resx` with `{name}` placeholders filled from the API `parameters`, then `Status_{status}`, then the English `detail`, then `Generic`. Never show `exception.Message` directly. A new API code needs an `ApiError_` entry; `ResourceTests` fails otherwise.
- **Values to the API are invariant** (`CultureInfo.InvariantCulture`); **values shown to people use the current culture**. Measures from the API ("2.5 kg") and unit tokens stay as written.
- **Leave room for longer text**: no fixed widths on buttons and labels; languages can run about 30% longer than English.
- **Culture**: cookie, then `Accept-Language`, then `en` (`Localization/Cultures.cs`, `/culture/set`). In Development the pseudo-language `qps-Ploc` shows text that skipped the resources: set it with `/culture/set?culture=qps-Ploc&redirectUri=/`.
- Do not hardcode `lang="en"` or English-only formats; `App.razor` sets `lang` from the current UI culture.
## Code conventions

- Pass C# values to `string` parameters with `@`: `Error="@_error"`. Without it Razor passes the literal text `"_error"`; only non-string parameters are read as expressions.
- `.razor`: public `[Parameter]` properties, state in private `_prefixed` fields, `@code` at the end of the file.
- Reusable components go in `Components/Shared/` (create the folder if missing) and receive data through parameters; they should not inject the client if they can receive the result instead.
- C# XML documentation follows `.kiro/steering/code-documentation.md`: only what the signature does not say.
- Never write a token, password or secret to a log, a readable cookie or client state. Use `TokenSessionStore`.
- Validate input with `DataAnnotations` on the form; real validation stays in the API.
- Accessibility: `Label` on every field, `Title`/`aria-label` on icon-only buttons, logical tab order, nothing that depends on color alone.

## Checklist before finishing

- [ ] `dotnet build src/Fargo.Web` passes with no errors and no new warnings.
- [ ] No chromatic color: `Get-ChildItem src/Fargo.Web -Recurse -Include *.razor,*.css,*.cs | Select-String -Pattern '#[0-9A-Fa-f]{3,8}\b|rgb\(|Color\.(Accent|Error|Success|Warning)'` shows only the neutral tokens defined in `app.css` and `AppTheme.cs`.
- [ ] Tested in light and dark modes: contrast, visible focus, error/warning states readable without color.
- [ ] Loading, empty and error states implemented.
- [ ] New route added to `NavMenu` when it is navigable.
- [ ] Commit message and PR follow `.kiro/steering/commit-messages.md` and `pull-requests.md`.
