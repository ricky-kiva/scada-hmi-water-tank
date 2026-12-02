using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ScadaHmiWaterTank.Controls
{
    /// <summary>
    /// Restricts a WPF TextBox to valid numeric percentage input in the range 0 to 100.
    /// </summary>
    public static class NumericInputHelper
    {
        public static readonly DependencyProperty IsPercentRestrictedProperty = DependencyProperty.RegisterAttached(
            "IsPercentRestricted",
            typeof(bool),
            typeof(NumericInputHelper),
            new PropertyMetadata(false, OnIsPercentRestrictedChanged));

        public static bool GetIsPercentRestricted(DependencyObject element)
        {
            return (bool)element.GetValue(IsPercentRestrictedProperty);
        }

        public static void SetIsPercentRestricted(DependencyObject element, bool value)
        {
            element.SetValue(IsPercentRestrictedProperty, value);
        }

        internal static string BuildCandidateText(
            string currentText,
            int selectionStart,
            int selectionLength,
            string insertedText)
        {
            var start = Math.Clamp(selectionStart, 0, currentText.Length);
            var length = Math.Clamp(selectionLength, 0, currentText.Length - start);
            return currentText[..start] + insertedText + currentText[(start + length)..];
        }

        internal static bool IsValidPartialPercent(string candidate)
        {
            if (string.IsNullOrEmpty(candidate))
            {
                return true;
            }

            var decimalSeparators = 0;
            var hasDigit = false;

            foreach (var ch in candidate)
            {
                if (ch is >= '0' and <= '9')
                {
                    hasDigit = true;
                    continue;
                }

                if (ch is '.' or ',')
                {
                    decimalSeparators++;
                    if (decimalSeparators > 1)
                    {
                        return false;
                    }

                    continue;
                }

                return false;
            }

            if (!hasDigit)
            {
                return true;
            }

            var normalized = candidate.Replace(',', '.');
            if (normalized.EndsWith('.'))
            {
                normalized += "0";
            }

            return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                && double.IsFinite(parsed)
                && parsed >= 0.0
                && parsed <= 100.0;
        }

        private static void OnIsPercentRestrictedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not TextBox textBox)
            {
                return;
            }

            if ((bool)e.NewValue)
            {
                textBox.PreviewTextInput += OnPreviewTextInput;
                textBox.PreviewKeyDown += OnPreviewKeyDown;
                DataObject.AddPastingHandler(textBox, OnPaste);
            }
            else
            {
                textBox.PreviewTextInput -= OnPreviewTextInput;
                textBox.PreviewKeyDown -= OnPreviewKeyDown;
                DataObject.RemovePastingHandler(textBox, OnPaste);
            }
        }

        private static void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (sender is not TextBox textBox)
            {
                return;
            }

            var candidate = BuildCandidateText(
                textBox.Text,
                textBox.SelectionStart,
                textBox.SelectionLength,
                e.Text);

            if (!IsValidPartialPercent(candidate))
            {
                e.Handled = true;
            }
        }

        private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Space)
            {
                e.Handled = true;
            }
        }

        private static void OnPaste(object sender, DataObjectPastingEventArgs e)
        {
            if (sender is not TextBox textBox || !e.DataObject.GetDataPresent(DataFormats.Text))
            {
                e.CancelCommand();
                return;
            }

            var pasted = e.DataObject.GetData(DataFormats.Text) as string ?? string.Empty;
            var candidate = BuildCandidateText(
                textBox.Text,
                textBox.SelectionStart,
                textBox.SelectionLength,
                pasted);

            if (!IsValidPartialPercent(candidate))
            {
                e.CancelCommand();
            }
        }
    }
}
