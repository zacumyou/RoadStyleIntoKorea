# Built-in translations and I18NEveryWhere (0.1.469)

RSIK registers its own dictionaries with the game localization manager. No translation mod or network connection is required at runtime. RSIK follows the game language by default. In the mod options, open Apply and choose Mod language to select any bundled language independently.

| Language | Locale |
| --- | --- |
| English | en-US |
| Korean | ko-KR |
| Simplified Chinese | zh-HANS |
| Traditional Chinese | zh-HANT |
| Japanese | ja-JP |
| Spanish | es-ES |
| Brazilian Portuguese | pt-BR |
| Polish | pl-PL |
| Italian | it-IT |
| French | fr-FR |
| Russian | ru-RU |
| German | de-DE |
| Standard Arabic | ar-SA |
| Egyptian Arabic | arz-EG |
| Bengali | bn-BD |
| Hausa | ha-NG |
| Hindi | hi-IN |
| Indonesian | id-ID |
| Marathi | mr-IN |
| Nigerian Pidgin | pcm-NG |
| Swahili | sw-KE |
| Telugu | te-IN |
| Urdu | ur-PK |
| Vietnamese | vi-VN |

All 24 dictionaries contain 650 keys: settings, tool labels, brush choices, fill controls, road-sign labels, tooltips and status messages. Road markings themselves retain Korean glyphs; this changes UI text, not meshes or textures. Asset-pack translations belong to the separate asset pack.

## Community overrides

The existing keys and flat `lang/<localeId>.json` files remain available to I18NEveryWhere. It remains optional. Native entries may require that mod's Overwrite option to replace them; merely editing the exported JSON does not change RSIK's embedded dictionaries. Prefer a separate community language pack so RSIK updates do not replace personal translations. The upstream override contract was previously reviewed on 2026-10-13; it was not retested live in this update.

## Maintaining translations

- English/Korean UI source: `localization/ui.json`; native settings/tool source: `src/Settings.cs` and `src/ToolText.cs`.
- Run `tools/generate-localization.cjs` after changing UI source. It generates the C# dictionary and UI fallback catalog.
- Additional language sources: `lang/<localeId>.json`. These are embedded into the DLL at build time. Missing future entries fall back to current English.
- `localization/reviewed-overrides.json` records terminology corrections. The checked-in language files are the build input; review helpers do not run during normal builds or gameplay.
- `tools/LocaleExport` invokes the compiled providers and actual game setting-key methods without loading the game. It exports all 24 native dictionaries. `tools/verify-localization.cjs` checks key parity, UI references, numeric values, shortcuts and whitespace in concatenated status fragments.
- Keep keys, control shortcuts, units, brand names and numeric values intact. Preserve leading/trailing whitespace. `RSIK.Menu.Language` is `ko` / `en` for the original languages and the locale ID for additional languages.

## Translation provenance and limits

The ten languages added in 0.1.384 used machine-translated drafts of public UI strings, followed by terminology corrections for the main tools, categories, road-sign labels and fill instructions. Chinese script variants were normalized locally. Native-speaker review of every sentence and in-game layout/language switching have not been performed.

`tools/draft-translations.py` is an explicit maintenance-only network helper; `tools/finalize-translations.py` applies reviewed terms and Chinese normalization. Neither is a runtime dependency. Draft caches and native-export checks are in `docs/i18n-0.1.384` and are not required in the distributed package.

In 0.1.469, ten additional languages used machine-assisted drafts with terminology edits. Egyptian Arabic and Nigerian Pidgin were drafted separately. All 24 compiled dictionaries were checked against the distributed files. Browser comparison covers the fill menu in Egyptian Arabic and Nigerian Pidgin with the base game UI set to English. Native-speaker review and in-game switching remain unverified.
