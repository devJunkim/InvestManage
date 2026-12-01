# WPF visual theme

The Windows client uses a light workspace surface, a dark sidebar, and teal primary actions. Shared brushes and control styles live in `src/InvestManage.Wpf/Themes/Light.xaml`; `App.xaml` loads that dictionary for every view. The sidebar and page header are defined in `MainWindow.xaml`.

Use `PrimaryButtonStyle` for the main action in a form and the default button style for secondary actions. Group boxes render as cards, while tables share the same row, selection, and header styling. View files remain separate for each section.
