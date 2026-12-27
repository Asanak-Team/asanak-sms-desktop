using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using AsanakSmsPanel.Services;

namespace AsanakSmsPanel
{
    public partial class ColumnPickerWindow : Window
    {
        private readonly ExcelTableData _table;
        public int SelectedColumnIndex { get; private set; }

        public ColumnPickerWindow(ExcelTableData table, string promptTitle)
        {
            InitializeComponent();
            _table = table;
            SelectedColumnIndex = 0;

            if (!string.IsNullOrWhiteSpace(promptTitle))
            {
                SubtitleText.Text = promptTitle;
            }

            for (int i = 0; i < _table.Headers.Count; i++)
            {
                ColumnsCombo.Items.Add(string.Format("{0} (ستون {1})", _table.Headers[i], i + 1));
            }
            if (ColumnsCombo.Items.Count > 0)
            {
                ColumnsCombo.SelectedIndex = 0;
            }
        }

        private void ColumnsCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            int idx = ColumnsCombo.SelectedIndex;
            if (idx < 0) return;

            SelectedColumnIndex = idx;
            PreviewListBox.Items.Clear();

            int limit = Math.Min(8, _table.Rows.Count);
            for (int r = 0; r < limit; r++)
            {
                List<string> row = _table.Rows[r];
                string val = idx < row.Count ? row[idx] : string.Empty;
                PreviewListBox.Items.Add(string.IsNullOrWhiteSpace(val) ? "(خالی)" : val);
            }
        }

        private void ConfirmButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
