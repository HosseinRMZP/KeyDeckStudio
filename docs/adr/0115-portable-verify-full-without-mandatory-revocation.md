# ADR 0115: Portable VerifyFull without mandatory revocation

- Status: Accepted; supersedes the revocation requirement in ADR 0102
- Date: 2026-07-27

## Context

Real DNS-addressed Neon acceptance proved that Npgsql `VerifyFull` successfully
validated the public certificate chain and endpoint hostname. The same
connection failed only when the additional
`Check Certificate Revocation=true` option was enabled.

Npgsql documents revocation checking as an optional extension that is not
implemented by every provider and certificate authority, and therefore keeps
it disabled by default. Requiring it made a valid `VerifyFull` deployment
unusable without improving hostname or chain validation.

## Decision

Keep `SslMode=VerifyFull`, system trust, credential redaction, bounded
timeouts, disabled GSS encryption and every existing payload restriction.
Do not additionally force Npgsql certificate-revocation checking.

The security projection reports this distinction explicitly. Inputs still
cannot override TLS, trust, root-certificate paths or revocation behavior.

## Consequences

The client continues to authenticate the certificate chain and exact DNS
hostname and retains man-in-the-middle protection. It no longer requires an
optional CA/provider revocation facility that is unavailable on the accepted
deployment. A future deployment may add a separately reviewed provider-specific
revocation or certificate-pinning policy without weakening `VerifyFull`.
