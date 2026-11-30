# Chart demo data

Start the API against a development database, then run:

```powershell
dotnet run --project samples/ChartDemoSeeder/ChartDemoSeeder.csproj
```

The tool creates a separate demo user with a random password and unique investment codes. It prints the credentials once. Two CAD accounts share one fund and hold two other investments. Approximately seven months of weekday prices and periodic buy/sell transactions give the Charts tab several lines and changing values. Existing users and investments are untouched.

The default API address is `https://localhost:7094/`. Pass a different base URL as the first argument if needed. This is generated demonstration data and must not be used as real market history.
