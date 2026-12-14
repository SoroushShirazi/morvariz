# Backend Error Handling Standard (Batch101 — as-built)

Taxonomy: Validation/Forbidden/NotFound/Conflict/DependencyUnavailable/Unexpected (+422 validation shape). Rules: no exception-for-flow (guards return Results); no swallowed exceptions (relay logs + dead-letters); no generic catch (GlobalExceptionHandler maps: cancel→silent, unique/FK/deadlock→409, connectivity→503, else 500; BadHttpRequest→422); no leaks (logs only; client gets problem+json + correlation ID). Frontend: centralized `ApiError.problem` interpretation. No change needed.
