# EF Core Entity Configuration Audit (Batch100)

Reviewed Configurations/*: PKs everywhere; required/optional match service validation; lengths justified (codes 16–200, notes ≤2000, payloads nvarchar(max)); money decimal(18,4)-class precision (M83b) separate from geometry (no invented clinical precision); RowVersion on mutables; delete behavior restrictive (no cascades wiping history); tenant filters on all roots; `UX_*` uniques per org-identity. No arbitrary lengths, no float money, no silent rounding found.
