using Hearthstone_Deck_Tracker;
using Hearthstone_Deck_Tracker.Utility.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

using Core = Hearthstone_Deck_Tracker.API.Core;
using Hearthstone_Deck_Tracker.Utility.Extensions;

namespace HDT_Reconnector
{
    public class Resize
    {
        public ResizeGrip resizeGrip;
        private bool resizeElement = false;
        private bool lmbDown = false;
        private Point mousePos;
        private UserControl panel;
        private FrameworkElement button;
        private OutlinedTextBlock buttonText;
        public ResizeSettings settings;
        public double UserScale { get; set; } = 1.0;

        public Resize(UserControl panel,
            FrameworkElement button,
            OutlinedTextBlock buttonText,
            ResizeSettings settings)
        {
            this.panel = panel;
            this.button = button;
            this.buttonText = buttonText;
            this.settings = settings;

            resizeGrip = new ReconnectResizeGrip();
            resizeGrip.MouseDown += ResizeGrip_MouseDown;
            resizeGrip.MouseMove += ResizeGrip_MouseMove;
            resizeGrip.MouseUp += ResizeGrip_MouseUp;
            resizeGrip.Visibility = Visibility.Collapsed;
            resizeGrip.IsVisibleChanged += ResizeGrip_IsVisibleChanged;
        }

        public bool RegisterWithOverlay()
        {
            try
            {
                OverlayExtensions.SetIsOverlayHitTestVisible(button, true);
                OverlayExtensions.SetIsOverlayHoverVisible(button, true);

                var movableElements = Utils.GetFieldValue(Core.OverlayWindow, "_movableElements")
                    as IDictionary<UIElement, ResizeGrip>;
                if (movableElements == null)
                {
                    PluginLog.Error("HDT movable overlay internals are unavailable. Reconnect remains enabled, but drag/resize is disabled.");
                    return false;
                }

                movableElements[button] = resizeGrip;
                OverlayExtensions.SetIsOverlayHitTestVisible(resizeGrip, true);
                return true;
            }
            catch (Exception ex)
            {
                TryRemoveMovableElement();
                SetResizeGripRegistration(false);
                PluginLog.Error("Could not register movable overlay. Reconnect remains enabled, but drag/resize is disabled:\n" + ex);
                return false;
            }
        }

        public void UnregisterFromOverlay()
        {
            if (lmbDown)
            {
                lmbDown = false;
                resizeElement = false;
                resizeGrip.ReleaseMouseCapture();
            }
            resizeGrip.MouseDown -= ResizeGrip_MouseDown;
            resizeGrip.MouseMove -= ResizeGrip_MouseMove;
            resizeGrip.MouseUp -= ResizeGrip_MouseUp;
            resizeGrip.IsVisibleChanged -= ResizeGrip_IsVisibleChanged;
            TryRemoveMovableElement();
            TryRemoveResizeGrip();
            SetOverlayRegistration(false);
        }

        private void ResizeGrip_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (resizeGrip.IsVisible)
                UpdatePosition(true);
        }

        private void TryRemoveMovableElement()
        {
            try
            {
                var movableElements = Utils.GetFieldValue(Core.OverlayWindow, "_movableElements")
                    as IDictionary<UIElement, ResizeGrip>;
                movableElements?.Remove(button);
            }
            catch (Exception ex)
            {
                PluginLog.Error("Could not unregister movable overlay element:\n" + ex);
            }
        }

        private void TryRemoveResizeGrip()
        {
            try
            {
                resizeGrip.Visibility = Visibility.Collapsed;
                Core.OverlayCanvas.Children.Remove(resizeGrip);
            }
            catch (Exception ex)
            {
                PluginLog.Error("Could not remove the reconnect resize grip:\n" + ex);
            }
        }

        private void SetResizeGripRegistration(bool enabled)
        {
            try
            {
                OverlayExtensions.SetIsOverlayHitTestVisible(resizeGrip, enabled);
            }
            catch (Exception ex)
            {
                PluginLog.Error("Could not update resize grip overlay registration:\n" + ex);
            }
        }

        private void SetOverlayRegistration(bool enabled)
        {
            SetResizeGripRegistration(enabled);

            try
            {
                OverlayExtensions.SetIsOverlayHitTestVisible(button, enabled);
                OverlayExtensions.SetIsOverlayHoverVisible(button, enabled);
            }
            catch (Exception ex)
            {
                PluginLog.Error("Could not update reconnect button overlay registration:\n" + ex);
            }
        }

        private void ResizeGrip_MouseUp(object sender, MouseButtonEventArgs e)
        {
            lmbDown = false;
            resizeElement = false;
            resizeGrip.ReleaseMouseCapture();
        }

        private void ResizeGrip_MouseDown(object sender, MouseButtonEventArgs e)
        {
            resizeGrip.CaptureMouse();
            lmbDown = true;
            var pos = User32.GetMousePos();
            mousePos = new Point(pos.X, pos.Y);
            var relativePos = panel.PointFromScreen(mousePos);

            if (Utils.PointInsideControl(relativePos, button.Width, button.Height, new Thickness(0)))
            {
                if (Math.Abs(relativePos.X - button.Width) < 30
                       && Math.Abs(relativePos.Y - button.Height) < 30)
                {
                    resizeElement = true;
                }
            }
        }

        private void ResizeGrip_MouseMove(object sender, MouseEventArgs e)
        {
            if (!lmbDown)
                return;

            var pos = User32.GetMousePos();
            var newPos = new Point(pos.X, pos.Y);
            var delta = new Point((newPos.X - mousePos.X), (newPos.Y - mousePos.Y));
            mousePos = newPos;

            if (resizeElement)
            {
                if (button.Height > 0 && !double.IsNaN(button.Height) && settings.FontSize > 0)
                {
                    // Maintain the button's shape, and fontsize >= 6
                    var ratio = Math.Max(6 / settings.FontSize, 1 + delta.Y / button.Height);
                    settings.Height *= ratio;
                    settings.Width *= ratio;
                    settings.FontSize *= ratio;
                }
            }
            else
            {
                var overlayWidth = Core.OverlayWindow.Width;
                var overlayHeight = Core.OverlayWindow.Height;
                if (overlayWidth > 0 && overlayHeight > 0 && !double.IsNaN(overlayWidth) && !double.IsNaN(overlayHeight))
                {
                    var scaleY = overlayHeight / Utils.Resolution.Y;
                    var scaleX = overlayWidth / Utils.Resolution.X;

                    // Ensure the top and left are inside the game window
                    settings.Top = Math.Max(0, Math.Min(Utils.Resolution.Y - settings.Height,
                        settings.Top + delta.Y / scaleY));
                    settings.Left = Math.Max(0, Math.Min(Utils.Resolution.X - settings.Width,
                        settings.Left + delta.X / scaleX));
                }
            }

            UpdatePosition(true);
        }

        public void UpdatePosition(bool updateResizeGrip = false)
        {
            var overlayWidth = Core.OverlayWindow.Width;
            var overlayHeight = Core.OverlayWindow.Height;
            if (double.IsNaN(overlayWidth) || double.IsNaN(overlayHeight) || overlayWidth <= 0 || overlayHeight <= 0)
                return;

            var scaleY = overlayHeight / Utils.Resolution.Y;
            var scaleX = overlayWidth / Utils.Resolution.X;

            // To keep the button's shape and size, here just apply autoscaling (0.8~1.3)
            var scale = Core.OverlayWindow.AutoScaling * UserScale;
            button.Width = settings.Width * scale;
            button.Height = settings.Height * scale;
            buttonText.FontSize = settings.FontSize * scale;

            // Ensure the button is inside the game window
            var newTop = Math.Max(0, Math.Min(overlayHeight - button.Height,
                settings.Top * scaleY));
            var newLeft = Math.Max(0, Math.Min(overlayWidth - button.Width,
                settings.Left * scaleX));

            Canvas.SetTop(panel, newTop);
            Canvas.SetLeft(panel, newLeft);
            Canvas.SetTop(button, newTop);
            Canvas.SetLeft(button, newLeft);

            if (updateResizeGrip)
            {
                resizeGrip.Width = button.Width;
                resizeGrip.Height = button.Height;
                Canvas.SetTop(resizeGrip, newTop);
                Canvas.SetLeft(resizeGrip, newLeft);
            }
        }


    }
}
