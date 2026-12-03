# Codex workspace guidance

## QA automation resources

- Use repository skills from `.agents/skills` when the request matches their `description` or when the user invokes a skill with `$skill-name`.
- Read `.agents/qa-project-context.md` before using either QA skill library. Project-specific stack and conventions take precedence over generic examples in the kit.
- Read only the relevant rule files before implementing or reviewing automation code:
  - `.agents/rules/automation_rules.md` for shared automation and test-data conventions.
  - `.agents/rules/api_rules.md` for API automation and OWASP security rules.
  - `.agents/rules/locator_strategy.md` for locator selection.
  - `.agents/rules/playwright_rules.md` for Playwright work.
  - `.agents/rules/selenium_rules.md` for Selenium work.
  - `.agents/rules/appium_rules.md` for Appium work.
  - `.agents/rules/delivery_checklist.md` before completing automation work.
- Invoke workflow skills with `$` and kebab-case, for example `$generate-locator` or `$analyze-flaky-tests`.

## Legacy tool-name compatibility

- Interpret tool names retained in migrated instructions by intent and use the callable Codex equivalent in the current session.
- Map `view_file` to a read-only filesystem command, `write_to_file`/`replace_file_content` to `apply_patch`, and `run_command`/`command_status` to shell execution and its wait mechanism.
- Map `read_url_content` to the available web or in-app browser capability.
- Map conceptual `browser_*` steps to the installed in-app browser skill and its current callable tools; do not invent unavailable tool calls.

## Working expectations

- Communicate and report results in concise, clear Vietnamese.
- Preserve the current local code state. Do not run state-changing Git commands such as `git pull`, `git checkout`, `git merge`, `git rebase`, or `git reset` unless the user explicitly requests them. Read-only Git inspection is allowed.
- Prefer stable semantic locators and smart waits; do not introduce fixed sleeps unless the user explicitly requires them.
- Keep test data unique, traceable, deterministic when seeded, and free of real personal information.
- Validate generated automation with the narrowest relevant test, lint, or compile command available in the target project.

## Codex Testing Kit integration (anhtester/codex-testing-kit)

- The kit's 26 skills, 7 rule files, `plans/` and `prompt_templates/` are installed locally in this repository. Source revision and local adaptations are recorded in `.agents/codex-testing-kit.json`; the upstream MIT license is in `.agents/licenses/codex-testing-kit.MIT.txt`.
- This project uses C# / .NET 10, xUnit, `WebApplicationFactory` and EF Core InMemory. Extend `tests/SportsCenterManagement.Tests` for backend automation; reuse its fixtures and `TestApiFactory` instead of scaffolding a second test framework by default.
- Java/TestNG/REST Assured and TypeScript/Playwright snippets are examples for other stacks. Do not install or generate another stack unless the user's task calls for it. No frontend is included here.
- Verify with `dotnet build SportsCenterManagement.sln`, then `dotnet test SportsCenterManagement.sln --no-build`. Use a relevant `--filter` when the task only changes a specific test area.

## QA skill library (petrkindlmann/qa-skills)

The 50 skills from `petrkindlmann/qa-skills` (MIT) are installed alongside the Codex Testing Kit in `.agents/skills`, so the directory holds 76 skills in total. There is no name collision between the two libraries, and neither adds a build dependency to the solution.

- Read `.agents/qa-project-context.md` first: it records this project's stack, test commands, environments, quality goals and risk areas, and every skill from this library checks it before asking discovery questions. Update it when the stack, test tooling or environments change instead of letting skills re-ask.
- Foundation skills: `qa-project-context`, `qa-start`, `test-strategy`, `test-planning`, `risk-based-testing`.
- Automation skills: `api-testing`, `unit-testing`, `playwright-automation`, `cypress-automation`, `contract-testing`, `database-testing`, `performance-testing`, `accessibility-testing`, `security-testing`, `visual-testing`, `mobile-testing`, `cross-browser-testing`.
- Quality and delivery skills: `test-reliability`, `selector-drift-recovery`, `ai-qa-review`, `ai-test-generation`, `ai-bug-triage`, `bug-reproduction`, `coverage-analysis`, `ci-cd-integration`, `release-readiness`, `quality-postmortem`, `qa-metrics`, `qa-dashboard`, `test-data-management`, `test-case-management`, `test-environments`, `test-suite-curation`, `email-testing`, `payment-testing`, `analytics-tracking-testing`, `observability-driven-testing`, `synthetic-monitoring`, `testing-in-production`, `shift-left-testing`, `chaos-engineering`, `compliance-testing`, `service-virtualization`, `test-migration`, `agentic-browser-testing`, `ai-system-testing`, `qa-do`, `qa-report-humanizer`, `qa-project-bootstrap`.
- The skill index is in `.agents/skills_index.json`. These skills reference Node/Python tooling (Zod, Playwright, pytest, `npx skills`, the `qa` runner); do not install npm packages or run `npx` for them unless the user explicitly asks. For this repository the default verification remains `dotnet build` plus `dotnet test`.
