# E2E pagination fixture

`many-projects.json` carries the same profile as `backend/content/site-content.json` and adds
19 published projects. The public home page must follow the API cursor past its first page of
20 to show all 22 projects.

[Run the suite](../../../../../WORKFLOW.md#end-to-end-tests) with
`pnpm --filter @mysite/web test:e2e` from `frontend/`. The runner imports both files into
its disposable public database and only the base file into the admin database. Never import
this fixture into the development database. The local `E2E_SKIP_DATA_PATH=1` mode skips both
imports and starts only the public Next.js process. CI rejects that mode.
