# Manual price history

The price history API supports manually entered market close prices and mutual fund NAVs.

```http
GET /api/v1/investment-items/{investmentItemId}/prices?from=YYYY-MM-DD&to=YYYY-MM-DD
PUT /api/v1/investment-items/{investmentItemId}/prices/manual
```

The PUT body contains `priceDate`, `price`, and `type` (`MarketClose`, `NetAssetValue`, or `Other`). It creates a new manual record or updates the existing manual record for the same investment, date, and type. Prices must be positive and fit the investment's configured decimal precision (up to eight places). The database's unique index also protects against duplicates.

The list is ordered newest first. The source is `Manual` so future CSV and provider prices can coexist without overwriting manual corrections.

## WPF entry

Sign in, open **Prices**, and choose **Load investments**. Select an investment, date, and price type, then enter the price or select **Copy previous** to use the latest earlier price for that type as a starting value. **Save price** creates or corrects the manual record and refreshes the history. Selecting a historical row fills the entry fields for correction. The investment picker remains available so the same date can be entered for another investment.

## CSV import

For one selected investment, choose a CSV file and preview it before importing. The required header is `Date,Price,Type`; dates use `YYYY-MM-DD`, prices use a period as decimal separator, and types are `MarketClose`, `NetAssetValue`, or `Other`.

```csv
Date,Price,Type
2026-11-26,20.0812,NetAssetValue
2026-11-27,20.1023,NetAssetValue
```

The preview reports invalid rows, duplicates in the file, and collisions with previously imported CSV prices. Import rejects the entire file if any issue remains. All accepted rows are saved in one database operation under source `CSV`; manual entries are kept separately. The API routes are `POST /api/v1/investment-items/{investmentItemId}/prices/csv/preview` and `/csv/import`, each accepting a JSON `csv` string.
