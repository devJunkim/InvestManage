# Investment valuation calculations

`GET /api/v1/investment-accounts/{accountId}/investments/{investmentItemId}/valuation?asOfDate=YYYY-MM-DD` returns an investment snapshot at the end of a trade date.

`GET /api/v1/investment-accounts/{accountId}/valuation?asOfDate=YYYY-MM-DD` aggregates assigned investments into an account snapshot. `GET /api/v1/users/{userId}/portfolio/valuation?asOfDate=YYYY-MM-DD` aggregates the user's accounts. Both include underlying snapshots and a missing-price count. A missing price for an investment with units makes the overall market value and gain unknown rather than understating them. Mixed account currencies are rejected until FX conversion exists.

Effective transactions exclude records replaced by a correction. Buys add amount plus acquisition fees to book cost. Reinvested distributions add units and cost and count as distribution income. Sells remove average cost per unit and calculate realized gain as proceeds less sale fees and removed cost. Cash distributions and standalone fees affect total gain without changing units. Transfer-ins use their recorded amount as initial cost; transfer-outs remove average cost without treating the transfer as a sale.

The latest price on or before the requested date is carried forward, with `priceDate` and `priceSource` returned so stale prices remain visible. NAV is preferred for funds, market close for other investments, and manual prices win ties with CSV prices. If no price exists, market value, unrealized gain, total gain, and return percentage are null. Values are expressed in the investment currency; currency conversion is not yet supported.

This is a portfolio performance estimate, **not a tax-ready Canadian ACB statement**. Canadian adjusted cost base can require pooling identical properties across taxable accounts, returns of capital, foreign-exchange conversion, and other adjustments not represented by the current transaction types. The return percentage is total gain divided by net contributions when those contributions are positive; it is not a time-weighted or money-weighted return.

See the [Canada Revenue Agency's mutual fund tax treatment guidance](https://www.canada.ca/en/revenue-agency/services/tax/individuals/topics/about-your-tax-return/tax-return/completing-a-tax-return/personal-income/line-12700-capital-gains/completing-schedule-3/tax-treatment-mutual-funds.html) for average cost, reinvested distributions, returns of capital, and foreign-currency treatment.
