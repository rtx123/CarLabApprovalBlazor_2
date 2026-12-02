using MudBlazor;

namespace BlazorApp.Web.Theming;

/// <summary>
/// MudBlazor theme built from the DGA "Foundations" Figma tokens (see wwwroot/css/dga-tokens.css).
/// Semantic mapping follows the Figma "Themes" collection (Light / Dark modes).
/// </summary>
public static class DgaTheme
{
    private static readonly string[] Font = ["IBM Plex Sans Arabic", "system-ui", "Segoe UI", "sans-serif"];

    public static MudTheme Create() => new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#1B8354",                 // Primary-SA-Flag / 600  (button-background-primary-default)
            PrimaryDarken = "#166A45",           // 700 (hovered)
            PrimaryLighten = "#54C08A",          // 400
            PrimaryContrastText = "#FFFFFF",
            Secondary = "#DBA102",               // Secondary-Gold / 600
            SecondaryContrastText = "#161616",
            Tertiary = "#80519F",                // Tertiary-Lavendar / 500
            TertiaryContrastText = "#FFFFFF",
            Info = "#1570EF",                    // Blue / 600
            Success = "#079455",                 // Green / 600
            Warning = "#DC6803",                 // Yellow / 600
            Error = "#D92D20",                   // Red / 600 (button-background-danger-primary-default)
            ErrorDarken = "#B42318",             // Red / 700 (hovered)
            Dark = "#1F2A37",

            Background = "#F9FAFB",              // background-body (Neutral 50)
            BackgroundGray = "#F3F4F6",          // Neutral 100
            Surface = "#FFFFFF",                 // background-card
            DrawerBackground = "#FFFFFF",
            DrawerText = "#384250",
            DrawerIcon = "#4D5761",
            AppbarBackground = "#FFFFFF",        // Nav Header component: white surface with a divider
            AppbarText = "#161616",

            TextPrimary = "#161616",             // text-default
            TextSecondary = "#6C737F",           // text-secondary-paragraph (Neutral 500)
            TextDisabled = "#9DA4AE",            // text-default-disabled (Neutral 400)
            ActionDefault = "#4D5761",
            ActionDisabled = "#9DA4AE",
            ActionDisabledBackground = "#E5E7EB",// background-disabled (Neutral 200)

            LinesDefault = "#D2D6DB",            // border-neutral-primary (Neutral 300)
            LinesInputs = "#9DA4AE",             // field-border-default (Neutral 400)
            Divider = "#E5E7EB",                 // border-neutral-secondary
            DividerLight = "#F3F4F6",            // border-neutral-tertiary
            TableLines = "#D2D6DB",              // table-cell-border
            TableStriped = "#F9FAFB",            // table-background-row-alt
            TableHover = "#F3F4F6",              // table-background-row-hovered
        },

        PaletteDark = new PaletteDark
        {
            Primary = "#1B8354",
            PrimaryDarken = "#166A45",
            PrimaryLighten = "#54C08A",
            PrimaryContrastText = "#FFFFFF",
            Secondary = "#DBA102",
            SecondaryContrastText = "#161616",
            Tertiary = "#80519F",
            TertiaryContrastText = "#FFFFFF",
            Info = "#1570EF",
            Success = "#079455",
            Warning = "#DC6803",
            Error = "#D92D20",
            ErrorDarken = "#B42318",

            Background = "#111927",              // background-body (Neutral 900)
            BackgroundGray = "#0D121C",          // background-white (Neutral 950)
            Surface = "#1F2A37",                 // background-card (Neutral 800)
            DrawerBackground = "#1F2A37",        // background-menu
            DrawerText = "#F3F4F6",
            DrawerIcon = "#D2D6DB",
            AppbarBackground = "#1F2A37",        // background-card (dark)
            AppbarText = "#FFFFFF",

            TextPrimary = "#FFFFFF",
            TextSecondary = "#E5E7EB",           // text-secondary-paragraph (Neutral 200)
            TextDisabled = "#9DA4AE",
            ActionDefault = "#D2D6DB",
            ActionDisabled = "#9DA4AE",
            ActionDisabledBackground = "#384250",

            LinesDefault = "#6C737F",            // border-neutral-primary (Neutral 500)
            LinesInputs = "#6C737F",
            Divider = "#384250",
            DividerLight = "#1F2A37",
            TableLines = "#4D5761",
            TableStriped = "#111927",
            TableHover = "#1F2A37",
        },

        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "4px",         // radius-sm: buttons, inputs, tags (cards use radius-lg in app.css)
            AppbarHeight = "72px",               // Nav Header height
        },

        // Desktop scale from the Typography collection (tablet/mobile steps are applied in app.css).
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = Font, FontSize = "1rem", FontWeight = "400", LineHeight = "1.5", LetterSpacing = "normal" },
            H1 = new H1Typography { FontFamily = Font, FontSize = "3rem",    FontWeight = "700", LineHeight = "1.25",  LetterSpacing = "normal" }, // display-lg 48/60
            H2 = new H2Typography { FontFamily = Font, FontSize = "2.25rem", FontWeight = "700", LineHeight = "1.222", LetterSpacing = "normal" }, // display-md 36/44
            H3 = new H3Typography { FontFamily = Font, FontSize = "1.875rem",FontWeight = "700", LineHeight = "1.267", LetterSpacing = "normal" }, // display-sm 30/38
            H4 = new H4Typography { FontFamily = Font, FontSize = "1.5rem",  FontWeight = "700", LineHeight = "1.333", LetterSpacing = "normal" }, // display-xs 24/32
            H5 = new H5Typography { FontFamily = Font, FontSize = "1.25rem", FontWeight = "600", LineHeight = "1.5",   LetterSpacing = "normal" }, // text-xl 20/30
            H6 = new H6Typography { FontFamily = Font, FontSize = "1.125rem",FontWeight = "600", LineHeight = "1.556", LetterSpacing = "normal" }, // text-lg 18/28
            Subtitle1 = new Subtitle1Typography { FontFamily = Font, FontSize = "1rem",     FontWeight = "500", LineHeight = "1.5", LetterSpacing = "normal" },
            Subtitle2 = new Subtitle2Typography { FontFamily = Font, FontSize = "0.875rem", FontWeight = "500", LineHeight = "1.429", LetterSpacing = "normal" },
            Body1 = new Body1Typography { FontFamily = Font, FontSize = "1rem",     FontWeight = "400", LineHeight = "1.5",   LetterSpacing = "normal" }, // text-md 16/24
            Body2 = new Body2Typography { FontFamily = Font, FontSize = "0.875rem", FontWeight = "400", LineHeight = "1.429", LetterSpacing = "normal" }, // text-sm 14/20
            Button = new ButtonTypography { FontFamily = Font, FontSize = "0.875rem", FontWeight = "500", LineHeight = "1.429", LetterSpacing = "normal", TextTransform = "none" },
            Caption = new CaptionTypography { FontFamily = Font, FontSize = "0.75rem", FontWeight = "400", LineHeight = "1.5", LetterSpacing = "normal" }, // text-xs 12/18
            Overline = new OverlineTypography { FontFamily = Font, FontSize = "0.75rem", FontWeight = "500", LineHeight = "1.5", LetterSpacing = "normal", TextTransform = "none" },
        },
    };
}
