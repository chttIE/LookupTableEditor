using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using Autodesk.Revit.DB;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LookupTableEditor.Extentions;
using LookupTableEditor.Models;
using LookupTableEditor.Services;
using LookupTableEditor.ViewModels.Dialog;
using LookupTableEditor.Views.Pages;
using Microsoft.Win32;

namespace LookupTableEditor.ViewModels;

public sealed class FormulaColumnChoice
{
    public string ColumnName { get; }
    public string DisplayName { get; }
    public FormulaColumnChoice(string name, string displayName) { ColumnName = name; DisplayName = displayName; }
}
public partial class FormulaKeySelection : ObservableObject
{
    public int Index { get; }
    public string DisplayName { get; }
    [ObservableProperty] private FamilyParameterModel? _parameter;
    public FormulaKeySelection(int index, string name) { Index = index; DisplayName = name; }
}
public partial class MainViewModel : BaseViewModel
{
    private readonly SizeTableService _sizeTableService;
    private readonly FamiliesService _familiesService;
    private string? _baseline;
    private string? _stagedFormula;
    private FamilyParameter? _stagedTarget;
    private string? _stagedDraft;
    private bool _loading;
    private int _selectedColumnIndex;
    public Func<bool>? CommitPendingEdits { get; set; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsTableNotExist))] private string? _curTableName;
    [ObservableProperty] private SizeTableInfo? _sizeTableInfo;
    [ObservableProperty] private bool _isFormulaPanelOpen;
    [ObservableProperty] private FamilyParameterModel? _selectedFormulaTarget;
    [ObservableProperty] private FormulaColumnChoice? _selectedFormulaResultColumn;
    [ObservableProperty] private string _formulaDefaultValue = string.Empty;
    [ObservableProperty] private int _formulaKeyCount;
    public ObservableCollection<string> SizeTableNames { get; }
    public ObservableCollection<FamilyParameterModel> FormulaParameters { get; }
    public ObservableCollection<FormulaColumnChoice> FormulaResultColumns { get; } = new();
    public ObservableCollection<FormulaKeySelection> FormulaKeys { get; } = new();
    public IReadOnlyList<int> FormulaKeyCounts => Enumerable.Range(0, Math.Max(1, ColumnCount)).ToArray();
    public bool HasTable => SizeTableInfo != null;
    public int RowCount => SizeTableInfo?.Table.Rows.Count ?? 0;
    public int ColumnCount => SizeTableInfo?.Table.Columns.Count ?? 0;
    public bool IsTableNotExist => CurTableName is not null && !SizeTableNames.Contains(CurTableName);
    public bool IsDirty => SizeTableInfo != null && (_baseline != Snapshot() || DraftPopulated || _stagedFormula != null);
    public string StatusText => !HasTable ? "Нет таблицы" : IsDirty ? "Есть несохранённые изменения" : "Изменений нет";
    public string FormulaPreview => BuildFormula() ?? "Заполните параметры формулы";
    public int? SelectedRowIndex { get; set; }
    public int SelectedColumnIndex { get => _selectedColumnIndex; set => _selectedColumnIndex = value; }
    public MainViewModel(SizeTableService service, AbstractParameterTypesProvider provider, FamiliesService families)
    {
        _sizeTableService = service; _familiesService = families;
        SizeTableNames = new(service.Manager.GetAllSizeTableNames().ToList());
        FormulaParameters = new(families.GetFamilyParameters());
        Load(SizeTableNames.FirstOrDefault());
    }
    private string Snapshot() => SizeTableInfo?.ConvertToString() ?? string.Empty;
    private string DraftSignature => string.Join("|", new[] { SelectedFormulaTarget?.Name ?? "", SelectedFormulaResultColumn?.ColumnName ?? "", FormulaDefaultValue, FormulaKeyCount.ToString(), string.Join(";", FormulaKeys.Select(k => k.Parameter?.Name ?? "")) });
    private bool DraftPopulated => SelectedFormulaTarget != null || SelectedFormulaResultColumn != null || !string.IsNullOrWhiteSpace(FormulaDefaultValue) || FormulaKeyCount > 0 || FormulaKeys.Any(k => k.Parameter != null);
    private void Changed() { OnPropertyChanged(nameof(IsDirty)); OnPropertyChanged(nameof(StatusText)); OnPropertyChanged(nameof(RowCount)); OnPropertyChanged(nameof(ColumnCount)); OnPropertyChanged(nameof(HasTable)); OnPropertyChanged(nameof(FormulaPreview)); }
    private void Attach(SizeTableInfo info)
    {
        info.Table.ColumnChanged += (_, __) => Changed(); info.Table.RowChanged += (_, __) => Changed(); info.Table.RowDeleted += (_, __) => Changed(); info.Table.Columns.CollectionChanged += (_, __) => Changed();
    }
    private void Load(string? name)
    {
        _loading = true; CurTableName = name; SizeTableInfo = name == null ? null : _sizeTableService.GetSizeTableInfo(name);
        if (SizeTableInfo != null) Attach(SizeTableInfo); ResetFormula(); _baseline = name != null && !_sizeTableService.Manager.HasSizeTable(name) ? null : Snapshot(); _loading = false; Changed();
    }
    partial void OnCurTableNameChanged(string? value) { if (!_loading && value != null) TrySelectTable(value); }
    public bool TrySelectTable(string? name) { if (name == CurTableName && SizeTableInfo?.Name == name) return true; if (!Guard()) return false; Load(name); return true; }
    public bool TryClose() => Guard();
    private bool Commit() => CommitPendingEdits?.Invoke() ?? true;
    private bool Guard()
    {
        if (!Commit()) return false; if (!IsDirty) return true;
        var answer = MessageBox.Show("Применить изменения к семейству?", "Таблица выбора", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Cancel) return false;
        return answer == MessageBoxResult.No || Apply();
    }
    private bool StructuralGuard()
    {
        if (!Commit()) return false;
        if (!DraftPopulated && _stagedFormula == null) return true;
        if (MessageBox.Show("Изменение столбцов удалит подготовленную формулу. Продолжить?", "Таблица выбора", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return false;
        ResetFormula(); Changed(); return true;
    }
    public bool TryReorderColumns() => StructuralGuard();
    private void ResetFormula()
    {
        _stagedFormula = null; _stagedTarget = null; _stagedDraft = null; SelectedFormulaTarget = null; SelectedFormulaResultColumn = null; FormulaDefaultValue = ""; FormulaKeyCount = 0; FormulaKeys.Clear();
        FormulaResultColumns.Clear(); if (SizeTableInfo != null) foreach (DataColumn c in SizeTableInfo.Table.Columns.Cast<DataColumn>().Skip(1)) FormulaResultColumns.Add(new FormulaColumnChoice(c.ColumnName, c.Caption));
        OnPropertyChanged(nameof(FormulaKeyCounts));
    }
    partial void OnSelectedFormulaTargetChanged(FamilyParameterModel? value) => Changed();
    partial void OnSelectedFormulaResultColumnChanged(FormulaColumnChoice? value) => Changed();
    partial void OnFormulaDefaultValueChanged(string value) => Changed();
    partial void OnFormulaKeyCountChanged(int value)
    {
        while (FormulaKeys.Count > value) FormulaKeys.RemoveAt(FormulaKeys.Count - 1);
        while (FormulaKeys.Count < value && SizeTableInfo != null && FormulaKeys.Count + 1 < ColumnCount) { int i = FormulaKeys.Count; var key = new FormulaKeySelection(i, SizeTableInfo.Table.Columns[i + 1].Caption); key.PropertyChanged += (_, __) => Changed(); FormulaKeys.Add(key); } Changed();
    }
    private string? BuildFormula()
    {
        if (SizeTableInfo == null || SelectedFormulaTarget == null || SelectedFormulaResultColumn == null || string.IsNullOrWhiteSpace(FormulaDefaultValue) || FormulaKeyCount < 1 || FormulaKeys.Count != FormulaKeyCount || FormulaKeys.Any(k => k.Parameter == null)) return null;
        int resultIndex = SizeTableInfo.Table.Columns.IndexOf(SelectedFormulaResultColumn.ColumnName); if (resultIndex <= FormulaKeyCount) return null;
        return DelimitedText.Formula(SizeTableInfo.Name ?? "", SelectedFormulaResultColumn.DisplayName, FormulaDefaultValue, SelectedFormulaTarget.FamilyParameter.StorageType == StorageType.String, FormulaKeys.Select(k => k.Parameter!.Name));
    }
    [RelayCommand] private void ToggleFormula() => IsFormulaPanelOpen = !IsFormulaPanelOpen;
    [RelayCommand] private void StageFormula() { var formula = BuildFormula(); if (formula == null) { MessageBox.Show("Заполните цель, результат, значение по умолчанию и последовательные ключи."); return; } _stagedFormula = formula; _stagedTarget = SelectedFormulaTarget!.FamilyParameter; _stagedDraft = DraftSignature; Changed(); }
    [RelayCommand] private void ClearFormula() { ResetFormula(); Changed(); }
    [RelayCommand] private void CreateNewTable()
    {
        if (!Guard()) return; var vm = new RequestTableNameVM(this, name => { if (name == null) return; if (!SizeTableNames.Contains(name)) SizeTableNames.Add(name); Load(name); }); DialogPage = new RequestTableName(vm);
    }
    [RelayCommand] private void OpenCsv()
    {
        if (!Guard()) return; var dialog = new OpenFileDialog { Filter = "CSV (*.csv)|*.csv" }; if (dialog.ShowDialog() != true) return;
        try { var info = _sizeTableService.OpenCsv(dialog.FileName); if (info.Name != null && !SizeTableNames.Contains(info.Name)) SizeTableNames.Add(info.Name); _loading = true; CurTableName = info.Name; SizeTableInfo = info; Attach(info); ResetFormula(); _baseline = null; _loading = false; Changed(); } catch (Exception ex) { _loading = false; MessageBox.Show(ex.Message); }
    }
    [RelayCommand] private void SaveSizeTable() { if (!Commit() || SizeTableInfo == null) return; try { _sizeTableService.SaveSizeTableOnTheDisk(SizeTableInfo); if (SizeTableInfo.FilePath != null) Process.Start(new ProcessStartInfo(SizeTableInfo.FilePath) { UseShellExecute = true }); } catch (Exception ex) { MessageBox.Show(ex.Message); } }
    public void PasteFromClipboard() { if (SizeTableInfo == null || !Clipboard.ContainsText() || !Commit()) return; try { SizeTableInfo.PasteFromClipboard(SelectedRowIndex ?? 0, SelectedColumnIndex); Changed(); } catch (Exception ex) { MessageBox.Show(ex.Message); } }
    [RelayCommand] private void Paste() => PasteFromClipboard();
    internal void ClearSelection(List<Cell> cells) { if (Commit()) { SizeTableInfo?.FillTableCells(cells); Changed(); } }
    [RelayCommand] private void AddRowOnTop() { if (Commit()) SizeTableInfo?.AddRow(SelectedRowIndex ?? RowCount); }
    [RelayCommand] private void RemoveRow() { if (Commit()) SizeTableInfo?.RemoveRow(SelectedRowIndex); }
    [RelayCommand] private void RemoveColumn() { if (!StructuralGuard()) return; SizeTableInfo?.RemoveColumn(SelectedColumnIndex); RefreshSizeTableInfo(); ResetFormula(); }
    [RelayCommand] private void AddNewColumn() { if (!StructuralGuard()) return; var vm = new SelectNewColumnViewModel(this, parameters => { parameters?.Where(fp => fp.IsSelected).ForEach(fp => SizeTableInfo?.AddHeader(fp.FamilyParameter)); RefreshSizeTableInfo(); ResetFormula(); }, _familiesService.GetFamilyParameters()); DialogPage = new SelectNewColumnPage(vm); }
    private void RefreshSizeTableInfo() { var info = SizeTableInfo; SizeTableInfo = null; SizeTableInfo = info; Changed(); }
    private bool Apply()
    {
        if (!Commit() || SizeTableInfo == null) return false;
        if (DraftPopulated && (_stagedFormula == null || _stagedDraft != DraftSignature)) { StageFormula(); if (_stagedDraft != DraftSignature) return false; }
        var result = _sizeTableService.Update(SizeTableInfo, _stagedTarget, _stagedFormula);
        if (result.Item1 == null) { MessageBox.Show(result.Item2 ?? "Ошибка применения"); return false; }
        SizeTableInfo = result.Item1; Attach(SizeTableInfo); if (!SizeTableNames.Contains(SizeTableInfo.Name!)) SizeTableNames.Add(SizeTableInfo.Name!); ResetFormula(); _baseline = Snapshot(); Changed(); return true;
    }
    [RelayCommand] private void UpdateTable() => Apply();
    [RelayCommand] private void GotoTelegram() => Process.Start(Settings.Default.TelegramUrl);
    [RelayCommand] private void GoToVacation() => Process.Start(Settings.Default.Vacation);
}
