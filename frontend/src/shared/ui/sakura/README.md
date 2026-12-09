# Sakura motion in Kotoba

Source: [`@dylanzm/sakura-ui` 0.2.0](https://www.npmjs.com/package/@dylanzm/sakura-ui), MIT, Copyright (c) 2026 DylanZM. Full license is retained in `LICENSE`.

`fx/` and `motion/` reuse the upstream canvas engine, context and spring helpers. `FxProvider.tsx` adapts the upstream provider to Motion's system reduced-motion hook and Kotoba's CSS. `palette.ts` reads Kotoba's semantic color tokens.

The shared `../Input.tsx` and `../Button.tsx` adapt the AnimeInput/AnimeButton interaction patterns to the existing auth forms: spring focus, typing dust, error shake/ドキッ, press squash and burst/ドン/カチッ. They retain Vietnamese labels, hint and error associations, native FormData/validation/autocomplete, password reveal, button loading and refs. Dust emits at the edited character on each input event, without a time throttle. `../input-caret.ts` uses native selection when available and the changed text span for email inputs (which do not expose selectionStart). It accounts for font metrics, padding, horizontal scrolling and the focus scale. Hidden passwords are measured as masking bullets; text is never painted or sent to the particle engine. Repeated identical characters in email can make diff-based positioning approximate because the native caret is unavailable.

Only Motion is installed as a runtime dependency, pinned in package.json/package-lock.json. This integration does not run the Sakura CLI or import its Tailwind/theme reset, icon morphing or invert flash. The existing Kotoba styles remain in charge. Buttons opt into effects with `effects`; the Google and submit buttons enable them, the password toggle stays quiet.

The canvas is decorative and ignores pointer events. Its animation loop runs only while particles exist, pauses when the document is hidden and cleans up on unmount. System reduced motion disables dust, bursts, text, shakes and focus/press springs; changing that setting also clears current particles. No auth values are stored in effects.

Verification: `npm run test:ui` includes real DOM transform and canvas checks with motion enabled/disabled, plus auth-form, accessibility, keyboard and responsive regression checks against mocked API responses.
