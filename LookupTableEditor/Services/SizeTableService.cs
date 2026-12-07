using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Serialization;
using Autodesk.Revit.DB;
using LookupTableEditor.Extentions;
using LookupTableEditor.Models;
using RevitApplication = Autodesk.Revit.ApplicationServices.Application;

namespace LookupTableEditor.Services;

public class SizeTableService : IDisposable
{
    static Encoding win1251 = Encoding.GetEncoding("Windows-1251");

    private readonly RevitApplication _app;
    private readonly Document _doc;
    private readonly AbstractParameterTypesProvider _parameterTypesProvider;
    public FamilySizeTableManager Manager { get; }
    public List<AbstractParameterType> AbstractParameterTypes { get; }

    public SizeTableService(
        Document doc,
        RevitApplication application,
        AbstractParameterTypesProvider parameterTypesProvider
    )
    {
        _doc = doc ?? throw new ArgumentNullException(nameof(doc));
        _app = application ?? throw new ArgumentNullException(nameof(application));
        _parameterTypesProvider =
            parameterTypesProvider
            ?? throw new ArgumentNullException(nameof(parameterTypesProvider));

        Manager = GetOrCreateSizeTableManager();

        var defs = GetDefenitionsOfParameterType();

        AbstractParameterTypes =
            defs?.Select(def => { try { return _parameterTypesProvider.FromDefinitionOfParameterType(def); } catch (ArgumentException) { return null; } }).Where(t => t is not null).Select(t => t!).ToList()
            ?? new();
    }

    public void Dispose()
    {
        Manager.Dispose();
    }

    private List<DefinitionOfParameterType>? GetDefenitionsOfParameterType()
    {
        var parametersTypes = _app.VersionNumber.ToInt() switch
        {
            2019 => Resource.ParametersTypes2020,
            2020 => Resource.ParametersTypes2020,
            2021 => Resource.ParametersTypes2021,
            2022 => Resource.ParametersTypes2022,
            2023 => Resource.ParametersTypes2023,
            2024 => Resource.ParametersTypes2024,
            _ => Resource.ParametersTypes2024,
        };
        using MemoryStream stream = new(parametersTypes);
        XmlSerializer xmlSerializer = new(typeof(List<DefinitionOfParameterType>));
        return xmlSerializer.Deserialize(stream) as List<DefinitionOfParameterType>;
    }

    private FamilySizeTableManager GetOrCreateSizeTableManager()
    {
        _doc.Run(
            "Create manager",
            () => FamilySizeTableManager.CreateFamilySizeTableManager(_doc, _doc.OwnerFamily.Id)
        );
        return FamilySizeTableManager.GetFamilySizeTableManager(_doc, _doc.OwnerFamily.Id)
            ?? throw new NullReferenceException(
                $"{nameof(FamilySizeTableManager.GetFamilySizeTableManager)} return null\n"
            );
    }

    public SizeTableInfo GetSizeTableInfo(string name)
    {
        SizeTableInfo sizeTableInfo = new(name, AbstractParameterTypes, _parameterTypesProvider);
        using var familySizeTable = Manager.GetSizeTable(name);

        sizeTableInfo.InsertFirstColumn();

        if (familySizeTable == null)
            return sizeTableInfo;

        for (var columnIndx = 1; columnIndx < familySizeTable.NumberOfColumns; columnIndx++)
        {
            var column = familySizeTable.GetColumnHeader(columnIndx);
            sizeTableInfo.AddHeader(column);
        }

        for (var rowIndex = 0; rowIndex < familySizeTable.NumberOfRows; rowIndex++)
        {
            var row = sizeTableInfo.Table.NewRow();
            sizeTableInfo.Table.Rows.Add(row);

            for (var columnIndex = 0; columnIndex < familySizeTable.NumberOfColumns; columnIndex++)
            {
                var val = familySizeTable.AsValueString(rowIndex, columnIndex);

                var dataColumn = sizeTableInfo.Table.Columns[columnIndex];

                row[dataColumn.ColumnName] =
                    dataColumn.DataType == typeof(double) ? val.ToDouble() : val;
            }
        }

        return sizeTableInfo;
    }

    public void SaveSizeTableOnTheDisk(SizeTableInfo tableInfo)
    {
        var folderPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        tableInfo.FilePath = Path.Combine(folderPath, tableInfo.Name + ".csv");

        using StreamWriter sw = new(tableInfo.FilePath, false, win1251);
        sw.Write(tableInfo.ConvertToString());
    }

    public SizeTableInfo OpenCsv(string path)
    {
        var info = new SizeTableInfo(Path.GetFileNameWithoutExtension(path), AbstractParameterTypes, _parameterTypesProvider);
        info.InsertFirstColumn();
        info.LoadCsv(DelimitedText.Decode(File.ReadAllBytes(path), win1251));
        return info;
    }

    public (SizeTableInfo?, string?) Update(SizeTableInfo tableInfo, FamilyParameter? target = null, string? formula = null)
    {
        string dir = Path.Combine(Path.GetTempPath(), "LookupTableEditor", Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, tableInfo.Name + ".csv");
            File.WriteAllText(path, tableInfo.ConvertToString(), win1251);
            using (var transaction = new Transaction(_doc, "Update lookup table"))
            {
                if (transaction.Start() != TransactionStatus.Started) throw new InvalidOperationException("Could not start transaction");
                try
                {
                    if (Manager.HasSizeTable(tableInfo.Name) && !Manager.RemoveSizeTable(tableInfo.Name)) throw new InvalidOperationException("Could not remove previous table");
                    using (var error = new FamilySizeTableErrorInfo())
                    {
                        bool imported = Manager.ImportSizeTable(_doc, path, error);
                        if (!imported || error.FamilySizeTableErrorType != FamilySizeTableErrorType.Undefined) throw new InvalidOperationException($"Import failed: {error.FamilySizeTableErrorType}, {error.InvalidHeaderText}, {error.InvalidRowIndex}, {error.InvalidColumnIndex}");
                    }
                    if (target != null && formula != null) _doc.FamilyManager.SetFormula(target, formula);
                    if (transaction.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("Transaction was not committed");
                }
                catch { if (transaction.GetStatus() == TransactionStatus.Started) transaction.RollBack(); throw; }
            }
            return (GetSizeTableInfo(tableInfo.Name!), null);
        }
        catch (Exception ex) { return (null, $"Возникла проблема:\n{ex.Message}"); }
        finally { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
