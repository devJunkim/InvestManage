# WPF dashboard

After signing in, open **Dashboard**. Choose all accounts or one account and an as-of date, then select **Refresh**. The cards show market value, total gain or loss, net contributions, and the number of held investments missing a price. The holdings table shows account, investment code and name, units, book cost, value, gain or loss, and the date of the price used.

When a held investment has no price on or before the selected date, market value and gain are shown as unavailable instead of zero. The dashboard displays the API's results; it does not recalculate financial figures locally. Currency conversion is not yet supported, so the API will reject a mixed-currency total.

After sign-in, the dashboard opens automatically. It refreshes when you return to its tab. For a new user, the dashboard directs you to create an account, assign an investment, record a buy transaction, and enter a price. If the API is unavailable, the error remains visible beside the dashboard status; use **Settings** to check the configured address.
