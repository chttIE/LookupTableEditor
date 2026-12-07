using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using Autodesk.Revit.DB;
using LookupTableEditor.Extentions;
using LookupTableEditor.Services;

namespace LookupTableEditor.Models;

public class SizeTableInfo
{
	private readonly List<AbstractParameterType> _abstractParameterTypes;
	private readonly string _headerDelimiter = ",";

	private readonly Dictionary<string, AbstractParameterType> _headerTypes = [];
	private readonly AbstractParameterTypesProvider _parameterTypesProvider;

	private readonly string _systemDecimalSeparator = CultureInfo
		.CurrentCulture
		.NumberFormat
		.NumberDecimalSeparator;

	public string? Name { get; set; }
	public string? FilePath { get; set; }

	public DataTable Table { get; } = new();

    public string GetHeaderType(DataColumn column) => _headerTypes.TryGetValue(column.Caption, out var type) ? type.SizeTablesTypeName : string.Empty;

	public SizeTableInfo(
		string? name,
		List<AbstractParameterType> abstractParameterTypes,
		AbstractParameterTypesProvider parameterTypesProvider
	)
	{
		Name = name;
		_abstractParameterTypes = abstractParameterTypes;
		_parameterTypesProvider = parameterTypesProvider;
	}

	public void InsertFirstColumn()
	{
		Table.Columns.Add("_", typeof(string));
		_headerTypes.Add("_", _parameterTypesProvider.Empty());
	}

	public void AddHeader(FamilySizeTableColumn column)
	{
		Type dataTableHeaderType = column.GetTypeForDataTable();
		AbstractParameterType headerType = _parameterTypesProvider.FromSizeTableColumn(column);
		string? name = column.Name;

		AddHeaderInternal(name, dataTableHeaderType, headerType);
	}

	public void AddHeader(FamilyParameter parameter)
	{
		string? name = parameter.Definition.Name;
		Type dataTableHeaderType = parameter.Definition.GetTypeForDataTable();
		AbstractParameterType headerType = _parameterTypesProvider.FromFamilyParameter(parameter);
		AddHeaderInternal(name, dataTableHeaderType, headerType);
	}

	private void AddHeaderInternal(
		string headerName,
		Type dataTableHeaderType,
		AbstractParameterType? headerType
	)
	{
		headerType = _abstractParameterTypes.FirstOrDefault(p => p.Equals(headerType));
		if (headerType is null)
			return;

		if (_headerTypes.TryAdd(headerName, headerType))
		{
			DataColumn tableColumn = Table.Columns.Add(headerName, dataTableHeaderType);
			tableColumn.Caption = headerName;
		}
	}

	public void AddRow(int? index)
	{
		if (index is null)
			return;
		Table.Rows.InsertAt(Table.NewRow(), index.Value);
	}

	public void RemoveColumn(int index)
	{
		if (index == 0)
			return;
		_headerTypes.Remove(Table.Columns[index].Caption);
		Table.Columns.RemoveAt(index);
	}

	public void RemoveRow(int? index)
	{
		if (index is null || Table.Rows.Count == index.Value)
			return;

		Table.Rows.RemoveAt(index.Value);
	}

	public string ConvertToString()
	{
		StringBuilder strBuilder = new();

		strBuilder.AppendLine(
			string.Join(
				_headerDelimiter,
				Table
					.Columns.Cast<DataColumn>()
					.Where(c => c is not null)
					.Select(c => (c, _headerTypes[c.Caption]))
					.Select(pair =>
						DelimitedText.Quote($"{GetHeaderForFirstColumn(pair.c)}{pair.Item2.SizeTablesTypeName}")
					)
			)
		);

		foreach (DataRow row in Table.Rows)
		{
			strBuilder.AppendLine(
				string.Join(
					_headerDelimiter,
					Table
						.Columns.Cast<DataColumn>()
						.Select(c => Validate(row[c].ToString() ?? string.Empty, c.DataType))
				)
			);
		}

		return strBuilder.ToString();
	}

	private string GetHeaderForFirstColumn(DataColumn c) =>
		c.Caption == "_" ? string.Empty : c.Caption;

	private string Validate(string str, Type columnType) =>
		columnType == typeof(string) ? ValidateAsText(str) : ValidateAsNumber(str);

	private string ValidateAsText(string str)
	{
		if (!str.IsValid())
			return str;
		return $"\"{str.Replace("\"", "\"\"")}\"";
	}

	private string ValidateAsNumber(string str) => str.Replace(_systemDecimalSeparator, ".");

	public void PasteFromClipboard(int rowIndex, int columnIndex) =>
        DelimitedText.Paste(Table, Clipboard.GetText(), rowIndex, columnIndex);

    public void LoadCsv(string text)
    {
        var rows = DelimitedText.Parse(text, ',');
        if (rows.Count == 0 || rows[0].Count == 0 || rows[0][0] != "") throw new FormatException("Invalid CSV header");
        for (int i = 1; i < rows[0].Count; i++)
        {
            string header = rows[0][i]; int marker = header.IndexOf("##", StringComparison.Ordinal);
            if (marker <= 0) throw new FormatException("Invalid CSV header: " + header);
            string name = header.Substring(0, marker), typeName = header.Substring(marker);
            var type = _abstractParameterTypes.FirstOrDefault(t => string.Equals(t.SizeTablesTypeName, typeName, StringComparison.OrdinalIgnoreCase));
            if (type is null || Table.Columns.Contains(name)) throw new FormatException("Unknown or duplicate CSV header: " + header);
            _headerTypes.Add(name, type);
            var column = Table.Columns.Add(name, typeName.StartsWith("##OTHER##", StringComparison.OrdinalIgnoreCase) ? typeof(string) : typeof(double));
            column.Caption = name;
        }
        for (int i = 1; i < rows.Count; i++) if (rows[i].Count != Table.Columns.Count) throw new FormatException("CSV row width does not match header");
        var data = string.Join("\n", rows.Skip(1).Select(row => string.Join("\t", row.Select(DelimitedText.Quote))));
        if (data.Length > 0) DelimitedText.Paste(Table, data, 0, 0);
    }

	public void FillTableCells(List<Cell> cells)
	{
		foreach (var cell in cells)
		{
			SetCellValue(Table, cell);
		}
	}

	private void SetCellValue(DataTable dataTable, Cell cell)
	{
		try
		{
			Type columnType = dataTable.Columns[cell.ColumnIndex].DataType;
			dataTable.Rows[cell.RowIndex][cell.ColumnIndex] =
				columnType == typeof(string) ? (object)cell.Text : string.IsNullOrWhiteSpace(cell.Text) ? DBNull.Value : cell.Text.ToDouble();
		}
		catch
		{
			// ignored
		}
	}
}
