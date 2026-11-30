# Selected-investment chart series

`GET /api/v1/users/{userId}/portfolio/investment-series?from=2026-01-01&to=2026-12-31&investmentItemIds={id}` accepts one to ten investment IDs. Repeat `investmentItemIds` to select more than one. The response contains a daily series per selected investment, in request order. If the same investment is held in multiple accounts for that user, its contributions and market value are aggregated across those accounts.

The range is inclusive and limited to ten years. A held investment without a price on or before a day has a null market value and gain for that day. Selected investments must be assigned to the user and share a currency; FX conversion is not yet available. The endpoint returns exact financial values; any chart smoothing must affect drawing only.
