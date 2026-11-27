# Configuration & Secret Hardening (Batch105)

Sources: appsettings (structure) + env + out-of-repo secret store. Verified: no real secrets in source (grep clean: no password=/secret=/key= assignments, no embedded SigningKey), no secrets in frontend bundle (BASE URL only), no secrets in logs (redaction tests), no insecure defaults, no prod fallback, no Test/Prod crossover, ValidateOnStart fail-fast (Jwt ≥32, Otp pepper ≥16). No vault invented; no rotation performed (unassigned). No changes needed.
