# Next task

## Objective

Add a fail-closed Community Phase A configuration and startup gate without
creating an executable API host. Keep Accounts disabled by default.

## First scope

- Define versioned, non-secret Community/Identity capability configuration with
  every remote capability false by default.
- Add a pure startup-readiness evaluator covering repository, signing-key
  reference, provider registration, HTTPS origin, migration state and account
  feature flag prerequisites.
- Return explicit blocked reasons and never accept plaintext secrets or start a
  listener.
- Prove Guest Mode and App/Agent startup remain independent of the gate.

## Acceptance criteria

- Default and incomplete configurations always evaluate as blocked.
- Enabling one flag cannot implicitly enable another capability.
- Configuration diagnostics redact references and contain no secret values.
- No API host, socket, provider call, credential store, database, migration,
  network operation or account UI exists.
- Release Build succeeds and all 252+ tests pass.

## Explicitly out of scope

- ASP.NET hosting, PostgreSQL/EF Core/Identity, signing keys and Google setup.
- Actual login/token issuance, deployment or secret storage.
- Account UI, uploads, social/media features, Camera Kit, cloud sync, Driver,
  elevation or system installation.
