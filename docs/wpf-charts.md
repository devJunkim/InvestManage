# WPF charts

Sign in and open **Charts**. Choose the whole portfolio, one account, or up to ten investments, then select a date preset or custom start and end dates. Select **Draw chart** to load the series. **Refresh choices** reloads accounts and investments after you change assignments.

**MarketValue** plots account or investment market value in its currency. **ReturnPercent** plots total gain divided by net contributions, when contributions are positive. **Normalized** sets the first available positive market value of each line to 100; later contributions can change this index, so it is a value comparison rather than a time-weighted return. Mixed-currency selections require separate charts until FX conversion is available.

Lines are smoothed for display. The plot reduces drawing points while retaining local highs, lows, and missing-price gaps. Hover details come from the complete daily API series and show exact reported values, including contributions. Missing values are not connected across gaps.
