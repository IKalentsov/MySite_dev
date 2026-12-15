# E2E pagination fixture

`many-projects.json` is a seed file, not product content. It carries the same profile as
`backend/content/site-content.json` and adds 19 published projects, so the home page has 22
published projects in total and has to follow the API cursor beyond its first page of 20.

Playwright's `e2e/global-setup.ts` seeds it before the specs run, so the documented local
commands do not need another manual step. In CI the workflow also seeds it explicitly.

To seed it by hand:

```powershell
# from backend/: $PWD/../frontend expands to the repository's frontend directory
dotnet run --project src/MySite.Web -- seed --file "$PWD/../frontend/apps/web/e2e/fixtures/many-projects.json"
```

The seed command never deletes a project missing from a file, so both seeds coexist. Set
`E2E_SKIP_DATA_PATH=1` to run only the stack-free Playwright specs.
