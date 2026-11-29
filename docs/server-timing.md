# Developer Server-Timing — Yousof

Opt in locally with `Diagnostics__ServerTiming=true` and
`ASPNETCORE_ENVIRONMENT=Development`, then call a messaging endpoint using the
development JWT instructions in the root README. Inspect the Server-Timing header
in browser Network tools or curl. Anonymous requests and non-Development hosts
never receive the header, even when the setting is enabled.

The request feature collects database scopes; OnStarting emits their durations
and app time **up to response headers**, not full response transfer time. Fixed
metric names avoid exposing query text, identifiers or service addresses.
Measurements are capped at eight and use invariant formatting. Responses are
no-store; no cross-origin Timing-Allow-Origin header is added.

This is a small diagnostic implementation, not distributed tracing. OpenTelemetry
would be the appropriate separate integration for cross-service spans. Scopes
finishing after headers have started cannot appear in that header.

Inspired by [Maarten Balliauw's article](https://blog.maartenballiauw.be/posts/2026-10-22-server-timing-headers-in-aspnet-core/);
header semantics: [W3C Server Timing](https://www.w3.org/TR/server-timing/).
