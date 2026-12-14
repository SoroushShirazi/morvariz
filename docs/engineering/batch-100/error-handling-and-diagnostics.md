# Error Handling & Diagnostics (Batch100)

Taxonomy: Validation/Forbidden/NotFound/Conflict/DependencyUnavailable/Unexpected (+422 validation shape). Policy: no exception-for-branching in hot paths (guards return Results); no swallowed exceptions (relay logs + dead-letters); no generic catch hiding (GlobalExceptionHandler maps: cancel→silent, unique/FK/deadlock→409, connectivity→503, else 500; BadHttpRequest→422); no secret/stack leaks (logs only). Frontend: centralized `ApiError.problem` interpretation + per-field validation display; no per-component server-error guessing. No changes needed.
