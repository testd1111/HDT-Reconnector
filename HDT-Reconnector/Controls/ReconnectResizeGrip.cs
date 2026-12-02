using System.Windows;
using System.Windows.Controls.Primitives;

namespace HDT_Reconnector
{
    internal sealed class ReconnectResizeGrip : ResizeGrip
    {
        static ReconnectResizeGrip()
        {
            // HDT writes the edit-mode visibility even while the button is hidden.
            // Coercion keeps that requested value for the next settings change.
            VisibilityProperty.OverrideMetadata(typeof(ReconnectResizeGrip),
                new FrameworkPropertyMetadata(Visibility.Visible, null,
                    (element, requested) => Settings.Instance.ShowReconnectButton ? requested : Visibility.Collapsed));
        }
    }
}
