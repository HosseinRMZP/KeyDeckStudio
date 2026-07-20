# Next task

## Objective

Begin Community Phase A with a minimal, disabled Authentication and Creator
Profile foundation. Do not expose account UI, connect to Google, create a cloud
resource, or enable `AccountsEnabled` in this slice.

## First scope

- Add only the smallest `KeyDeckStudio.Identity` domain/Application boundary and
  a disabled `KeyDeckStudio.Community.Api` composition-root scaffold if needed.
- Model versioned `UserAccount`, `ExternalIdentity`, `CreatorProfile`,
  `UserSession`, and hashed/rotating `RefreshTokenRecord` contracts.
- Keep PostgreSQL, ASP.NET Core Identity, Google configuration and every remote
  endpoint behind disabled configuration with fake/in-memory test adapters only.

## Procedure

1. Re-read ADR 0013 and `AUTHENTICATION.md`; define explicit Phase A threat and
   data boundaries.
2. Add versioned validated contracts and tests without secrets or migrations.
3. Prove Guest Mode and current App/Agent startup do not depend on the new
   projects or network.
4. Run Release Build and all tests; update security/privacy evidence.

## Acceptance criteria

- All future feature flags, including `AccountsEnabled`, still default to false.
- No listening network endpoint, real provider call, token, credential-store
  write, PostgreSQL migration, or account UI is introduced.
- Current local automation remains operational and all 212+ tests pass.
- No new feature, Driver, elevation, system installation, or external write.

## Explicitly out of scope

- Exclusive foreground-key suppression.
- Driver or HID filter work.
- Google sign-in execution, email/password, production token issuance,
  PostgreSQL deployment/migrations, account UI, uploads, social/media features,
  Camera Kit, or another large feature.
