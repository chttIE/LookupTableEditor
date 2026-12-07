using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using LookupTableEditor.Models;
using LookupTableEditor.ViewModels;

namespace LookupTableEditor.Views;

public partial class MainWindow : Window
{
    private readonly BlurEffect _blurEffect = new BlurEffect { Radius = 6 };
    private readonly MainViewModel _viewModel;
    private bool _restoringSelection;

    public MainWindow(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        _viewModel.OnPageLoaded += ViewModel_OnPageLoaded;
        _viewModel.CommitPendingEdits = () => dg_Table.CommitEdit(DataGridEditingUnit.Cell, true) && dg_Table.CommitEdit(DataGridEditingUnit.Row, true);
        var area = SystemParameters.WorkArea;
        Width = Math.Max(MinWidth, Math.Min(Width, area.Width));
        Height = Math.Max(MinHeight, Math.Min(Height, area.Height));
    }

    private void ViewModel_OnPageLoaded(Page? page)
    {
        MainBody.Effect = page is null ? null : _blurEffect;
        MainBody.IsHitTestVisible = page is null;
    }

    private void TableSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_restoringSelection || !IsLoaded) return;
        if (_viewModel.TrySelectTable(TableSelector.SelectedItem as string)) return;
        _restoringSelection = true;
        try { TableSelector.GetBindingExpression(ComboBox.SelectedItemProperty)?.UpdateTarget(); }
        finally { _restoringSelection = false; }
    }

    private void Window_Closing(object? sender, CancelEventArgs e) => e.Cancel = !_viewModel.TryClose();

    private static bool IsTextEditing(DependencyObject? source)
    {
        while (source != null)
        {
            if (source is TextBoxBase || source is PasswordBox) return true;
            source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }
        return false;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.O) { Execute(_viewModel.OpenCsvCommand); e.Handled = true; return; }
            if (e.Key == Key.S) { Execute(_viewModel.SaveSizeTableCommand); e.Handled = true; return; }
            if (e.Key == Key.Enter) { Execute(_viewModel.UpdateTableCommand); e.Handled = true; return; }
            if (e.Key == Key.V && dg_Table.IsKeyboardFocusWithin && !IsTextEditing(e.OriginalSource as DependencyObject))
            { Execute(_viewModel.PasteCommand); e.Handled = true; return; }
        }
        if (e.Key != Key.Delete || !dg_Table.IsKeyboardFocusWithin || IsTextEditing(e.OriginalSource as DependencyObject)) return;
        var cells = new List<Cell>();
        foreach (var selected in dg_Table.SelectedCells)
        {
            if (selected.Item is not DataRowView row) continue;
            var column = GetColumn(selected.Column);
            int rowIndex = row.Row.Table.Rows.IndexOf(row.Row);
            if (column != null && rowIndex >= 0) cells.Add(new Cell(string.Empty, rowIndex, column.Ordinal));
        }
        _viewModel.ClearSelection(cells);
        e.Handled = true;
    }

    private static void Execute(ICommand command) { if (command.CanExecute(null)) command.Execute(null); }

    private DataColumn? GetColumn(DataGridColumn column)
    {
        var table = _viewModel.SizeTableInfo?.Table;
        if (table is null) return null;
        string name = column.SortMemberPath;
        if (string.IsNullOrEmpty(name) && column is DataGridBoundColumn bound && bound.Binding is Binding binding)
            name = binding.Path?.Path ?? string.Empty;
        return table.Columns.Contains(name) ? table.Columns[name] : null;
    }

    private void dg_Table_AutoGeneratingColumn(object sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        var column = _viewModel.SizeTableInfo?.Table.Columns[e.PropertyName];
        if (column is null) return;
        e.Column.SortMemberPath = column.ColumnName;
        string type = _viewModel.SizeTableInfo?.GetHeaderType(column) ?? string.Empty;
        var header = new StackPanel();
        header.Children.Add(new TextBlock { Text = column.Ordinal == 0 ? "Описание" : column.Caption, FontWeight = FontWeights.SemiBold });
        if (!string.IsNullOrEmpty(type)) header.Children.Add(new TextBlock { Text = type.TrimStart('#').Replace("##", " · "), FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)) });
        e.Column.Header = header;
    }

    private void dg_Table_SelectedCellsChanged(object sender, SelectedCellsChangedEventArgs e)
    {
        var selected = dg_Table.SelectedCells.FirstOrDefault();
        if (selected.Item is DataRowView row)
            _viewModel.SelectedRowIndex = Math.Max(0, row.Row.Table.Rows.IndexOf(row.Row));
        else _viewModel.SelectedRowIndex = 0;
        _viewModel.SelectedColumnIndex = selected.Column != null ? GetColumn(selected.Column)?.Ordinal ?? 0 : 0;
    }

    private void dg_Table_ColumnReordering(object sender, DataGridColumnReorderingEventArgs e)
    {
        var column = GetColumn(e.Column);
        if (column is null || column.Ordinal == 0 || !_viewModel.TryReorderColumns()) e.Cancel = true;
    }

    private void dg_Table_ColumnReordered(object sender, DataGridColumnEventArgs e)
    {
        if (e.Column.DisplayIndex == 0) e.Column.DisplayIndex = 1;
        foreach (var gridColumn in dg_Table.Columns.OrderBy(c => c.DisplayIndex))
        {
            var column = GetColumn(gridColumn);
            if (column != null && column.Ordinal != gridColumn.DisplayIndex) column.SetOrdinal(gridColumn.DisplayIndex);
        }
    }
}
