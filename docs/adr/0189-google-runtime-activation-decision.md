# ADR 0189: Google runtime activation remains rejected

- Status: Accepted for Phase 2D disabled identity foundation
- Date: 2026-07-29

## Context

ADR 0188 closed the complete internal preparation-to-authenticated-callback
foundation and required a new explicit decision before runtime activation. The
user delegated selection of the next step, so the current host and
configuration surfaces were audited against the final four-reference builder.

## Decision

Do not activate Google sign-in yet.

The current runtime is deliberately unable to construct the final composition:

- `Program.cs` reads readiness from the always-unavailable source and registers
  no identity composition.
- `CommunityApiEndpointManifest` accepts exactly three disabled-host `GET`
  routes and rejects every additional route.
- the listener is HTTP loopback-only and is not a reviewed public HTTPS
  termination boundary;
- the non-secret identity configuration carries signing and provider
  registration references, while final construction also requires distinct
  persistence-connection and refresh-hash references;
- no reviewed runtime lifetime owner joins the two fixed-endpoint handlers,
  protected-reference resolver, final composition and host shutdown;
- no authenticated response contract or abuse-control admission has been
  selected for a public route.

The next implementation step is limited to one strict, non-secret, disabled
activation-intent configuration contract. It must carry the four distinct
protected references and all existing independent timeout bounds needed by the
final builder, reject unknown or partial values, contain no secret payload, and
remain unconsumed by `Program.cs`.

## Consequences

No route, runtime registration, response serialization, network listener
change or UI is added. The existing endpoint manifest and unavailable readiness
source continue to make accidental activation impossible. All 66 focused
configuration, readiness, endpoint-manifest and disabled-host process cases
pass.

After the configuration contract is complete, a separate reviewed decision is
still required for runtime ownership and HTTPS/route exposure. Adding the
contract does not authorize either.
