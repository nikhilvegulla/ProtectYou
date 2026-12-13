# ProtectYou Claims Workbench: frontend

Angular 19 frontend for the Claims Workbench. Setup, run instructions, architecture and limitations are in the
[repository README](../../README.md); the coding rules are in section 7 of
`.cursor/skills/protectyou-engineering-standards/SKILL.md`.

```bash
npm install                                  # once
npm start                                    # http://localhost:4200, /api proxied to https://localhost:7097
npm run build                                # production build to dist/protectyou-web
npx ng test --watch=false --browsers=ChromeHeadless
```

Start the ProtectYou API (`https` profile) before `npm start`; the dev server forwards `/api` to it via `proxy.conf.json`.
