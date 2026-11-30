# Manual price history

The price history API supports manually entered market close prices and mutual fund NAVs.

```http
GET /api/v1/investment-items/{investmentItemId}/prices?from=YYYY-MM-DD&to=YYYY-MM-DD
PUT /api/v1/investment-items/{investmentItemId}/prices/manual
```

The PUT body contains `priceDate`, `price`, and `type` (`MarketClose`, `NetAssetValue`, or `Other`). It creates a new manual record or updates the existing manual record for the same investment, date, and type. Prices must be positive and fit the investment's configured decimal precision (up to eight places). The database's unique index also protects against duplicates.

The list is ordered newest first. The source is `Manual` so future CSV and provider prices can coexist without overwriting manual corrections.
