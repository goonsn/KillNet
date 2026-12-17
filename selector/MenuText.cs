namespace KillNetSelector
{
    internal sealed class MenuText
    {
        internal string Caption { get; private set; }
        internal string Header { get; private set; }
        internal string Title { get; private set; }
        internal string Warning { get; private set; }
        internal string Session { get; private set; }
        internal string Escape { get; private set; }
        internal string Skip { get; private set; }
        internal string Navigate { get; private set; }

        private MenuText() { }

        private static readonly MenuText English = new MenuText
        {
            Caption = "ULTRAKILL — Multiplayer mod selection",
            Header = "MULTIPLAYER",
            Title = "CHOOSE ONE MOD",
            Warning = "These mods are mutually exclusive.",
            Session = "Only one can run this session.",
            Escape = "ESC",
            Skip = "PLAY WITHOUT THESE MODS",
            Navigate = "NAVIGATE"
        };

        private static readonly MenuText French = new MenuText
        {
            Caption = "ULTRAKILL — Choix du mod multijoueur",
            Header = "MULTIJOUEUR",
            Title = "CHOISIS UN MOD",
            Warning = "Ces mods sont incompatibles.",
            Session = "Un seul sera actif pour cette partie.",
            Escape = "ÉCHAP",
            Skip = "JOUER SANS CES MODS",
            Navigate = "NAVIGUER"
        };

        internal static MenuText ForSystem() => ForLanguage(DisplayLanguage.French());
        internal static MenuText ForLanguage(bool french) => french ? French : English;
    }
}
