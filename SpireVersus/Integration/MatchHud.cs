using Godot;

namespace SpireVersus.Integration
{
    internal sealed class MatchHud
    {
        private readonly Label heading, lives, status;
        private string lastStatus;
        internal MatchHud(CanvasLayer layer)
        {
            var panel = VersusUi.InfoPanel(12);
            layer.AddChild(panel);
            panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
            panel.OffsetLeft = -324;
            panel.OffsetRight = -20;
            panel.OffsetTop = 82;
            panel.OffsetBottom = 82;
            var column = VersusUi.Column(2);
            column.MouseFilter = Control.MouseFilterEnum.Ignore;
            panel.AddChild(column);
            heading = VersusUi.Text("", 20, true);
            lives = VersusUi.Text("", 19);
            status = VersusUi.Text("", 20);
            foreach (var label in new[] { heading, lives, status }) column.AddChild(label);
        }

        internal void Display(string title, string counters, string message)
        {
            if (heading.Text != title) heading.Text = title;
            if (lives.Text != (counters ?? "")) lives.Text = counters ?? "";
            lives.Visible = !string.IsNullOrEmpty(counters);
            if (message == lastStatus) return;
            lastStatus = message;
            status.Text = message ?? "";
            status.Visible = !string.IsNullOrEmpty(message);
            status.AddThemeColorOverride("font_color", message switch
            {
                "Your turn" => new Color(.66f, .95f, .70f),
                "Opponent’s turn" => new Color(1f, .80f, .51f),
                _ => VersusUi.Cream
            });
        }
    }
}
