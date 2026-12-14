# UAT-03 Digital Design (Batch99 closure)

Purpose: design on exact source assets. Actor/perm: designer `design.upload/review`. Entry: `/org/:id/studio` (lazy). API: asset metadata + versions + review notes; StudioService/AssetStore; records DigitalAsset/CaseAssetLink/Review.
Expected: version-pinned source, explicit units, saved review context, correct restore. Actual: TRACED (mocked Studio in 97/97, version-chain tests) + HUMAN (design suitability, GPU equivalence open). No clinical claims.
