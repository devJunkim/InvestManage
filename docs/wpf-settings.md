# WPF API settings

Open **Settings** to change the API base URL, then select **Save** and restart InvestManage. The default is `https://localhost:7094/`. Settings are stored per Windows user at `%LOCALAPPDATA%\InvestManage\settings.json`; the WPF app does not store SQL Server credentials.

The API must run separately. The **Check API** button in the window header tests the active address and reports an offline or timeout error if it cannot be reached. A saved address takes effect on the next launch.
