# OAuth Status — Investigated, Not Applicable

## What was searched

Repo-wide grep over `src/` for `oauth`, `oidc`, `openid`,
`authorization_code`, `client_secret`, and partner `access_token` flows:
no OAuth/OIDC client or server code exists for partners. The only token
system is the user session stack: `IJwtIssuer`/`JwtIssuer` (HS256, 15-min
access tokens) plus opaque refresh tokens in the HttpOnly `dl.refresh`
cookie with CSRF (`Api/Identity/AuthCookies.cs`), covered by
`M36CookieSessionTests` and `TokenStorageContractTests`.

## Why OAuth does not apply here

Partner access is machine-to-machine (M2M) with no delegated user flow:
there is no browser redirect, no user consent, and no third-party
authorization server. The supported mechanism is org-scoped API keys
(`dlp_`, hash-only, narrow `partner.*` scopes) resolved per request by
`PartnerAuth.ResolveAsync`, which is sufficient for server clients calling
the versioned read surface plus the tracking callback.

## What enabling OAuth would require (not built)

Confidential-client registration per partner, redirect URI validation,
authorization-code flow with PKCE for public clients, a consent screen
mapping users to `partner.*` scopes, access/refresh lifetimes and rotation,
revocation/introspection endpoints, and either mTLS or `private_key_jwt`
for client authentication.

## Explicitly NOT claimed

No OAuth2/OIDC support is claimed for partners. There are no partner
token, authorize, consent, JWKS, or discovery endpoints, and none appear
in `/openapi/v1.json` partner paths. Do not document or demo OAuth for
this hub until an authorization server ships and the contract tests cover it.
