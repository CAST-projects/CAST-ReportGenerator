/*
 *   Copyright (c) 2019 CAST
 *
 * Licensed under a custom license, Version 1.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License, accessible in the main project
 * source code: Empowerment.
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 *
 */
using CastReporting.Reporting.Builder.BlockProcessing;
using CastReporting.Reporting.Helper;
using CastReporting.Reporting.ReportingModel;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;


namespace CastReporting.Reporting.Builder
{
    internal class ExcelDocumentBuilder : DocumentBuilderBase
    {
        public string StrFinalTempFile { get; set; }
        // ReSharper disable once InconsistentNaming
        public ReportData reportData { get; set; }

        #region CONSTRUCTORS

        /// <summary>
        /// 
        /// </summary>
        /// <param name="client"></param>
        /// <param name="tmpRepFlexi"></param>
        public ExcelDocumentBuilder(ReportData client, string tmpRepFlexi)
            : base(client)
        {
            StrFinalTempFile = tmpRepFlexi;
            reportData = client;
        }
        #endregion CONSTRUCTORS

        #region METHODS


        ///// <summary>
        ///// Returns the block configuration of the block item given in parameter.
        ///// </summary>
        ///// <param name="block">Block where the block configuration parameters will be found.</param>
        ///// <returns>The block configuration of the block item given in parameter.</returns>
        protected override BlockConfiguration GetBlockConfiguration(BlockItem block)
        {
            // TODO : Finalize Excel alimentation
            return null;
        }

        protected new virtual BlockConfiguration GetBlockConfiguration(string description)
        {
            return GetBlockConfiguration(description, null);
        }


        protected new static BlockConfiguration GetBlockConfiguration(string alias, string tag)
        {
            BlockConfiguration back = new BlockConfiguration();

            string[] optionList = null;
            string blockOptionStr = "";
            if (!string.IsNullOrWhiteSpace(alias))
            {
                optionList = alias.Replace(@"\r\n", string.Empty).Split(';');
                blockOptionStr = !string.IsNullOrWhiteSpace(tag) ? tag.Replace(@"\r\n", string.Empty) : string.Empty;
            }
            else if (!string.IsNullOrWhiteSpace(tag))
            {
                optionList = tag.Replace(@"\r\n", string.Empty).Split(';');
                if (optionList.Length >= 3)
                {
                    blockOptionStr = optionList[2];
                }
            }
            if (null == optionList || optionList.Length < 2) return back;
            back.Type = optionList[0];
            back.Name = optionList[1];
            if (optionList.Length > 2 && string.IsNullOrWhiteSpace(blockOptionStr))
            {
                blockOptionStr += $",{optionList.Skip(2).Aggregate((current, next) => $"{current},{next}")}";
            }
            back.Options = string.IsNullOrWhiteSpace(blockOptionStr) ? new Dictionary<string, string>() : ParseOptions(blockOptionStr);
            return back;
        }

        /// <summary>
        /// Returns all block contained into the container given in argument.
        /// </summary>
        /// <param name="container">Container where the block items will be found.</param>
        /// <returns>All block contained into the container given in argument.</returns>
        protected override List<BlockItem> GetBlocks(OpenXmlPartContainer container)
        {
            // TODO : Finalize Excel alimentation


            throw new NotImplementedException();

        }


        public override void BuildDocument()
        {
            string strTargetFile = ReportData.FileName;
            string fileName = StrFinalTempFile;

            if (strTargetFile != "")
            {
                BuildReportTemplateEFPFlexi(fileName);
            }
            else
            {
                throw new InvalidOperationException("Unable to file the Workbook");
            }
        }


        private static void SetCellValue(CellType cell, string value)
        {
            if (decimal.TryParse(value, out decimal dx))
            {
                cell.CellValue = new CellValue(dx.ToString("G", NumberFormatInfo.InvariantInfo));
                cell.DataType = CellValues.Number;
            }
            else
            {
                cell.CellValue = new CellValue(value);
                cell.DataType = CellValues.String;
            }
        }

        // ReSharper disable once InconsistentNaming
        private const string FLEXI_PREFIX = "RepGen:";

        [SuppressMessage("ReSharper", "InconsistentNaming")]
        private class TableInfo
        {
            public Cell cell { get; set; }
            public TableDefinition table { get; set; }
        }

        /// <summary>
        /// Rows generated by a table. They are not added to the worksheet held in memory, which would take
        /// several times the size of the file: they are created one by one while the worksheet is written.
        /// </summary>
        private class GeneratedRows
        {
            public uint FirstRowIndex { get; set; }
            public int FirstColumn { get; set; }
            public int Columns { get; set; }
            public int Count { get; set; }
            public TableDefinition Table { get; set; }
            public int SkippedRows { get; set; } // rows of the table already written elsewhere

            public IEnumerable<Row> Create()
            {
                using (IEnumerator<string> data = Table.Data.Skip(SkippedRows * Columns).GetEnumerator())
                {
                    for (uint rowIndex = FirstRowIndex; rowIndex < FirstRowIndex + Count; rowIndex++)
                    {
                        Row row = new Row { RowIndex = rowIndex };
                        for (int column = FirstColumn; column < FirstColumn + Columns && data.MoveNext(); column++)
                        {
                            Cell cell = new Cell();
                            SetCellValue(cell, data.Current);
                            cell.CellReference = GetColumnLetters(column) + rowIndex;
                            cell.StyleIndex = 0;
                            row.Append(cell);
                        }
                        yield return row;
                    }
                }
            }
        }

        private void BuildReportTemplateEFPFlexi(string strTargetFile)
        {
            string fileName = strTargetFile;

            var tableTargets = new List<TableInfo>();
            // worksheets to write with their generated rows, by part
            var streamedSheets = new Dictionary<Uri, string>();

            using (SpreadsheetDocument workbook = SpreadsheetDocument.Open(fileName, true))
            {
                var workbookPart = workbook.WorkbookPart;
                var sharedStringPart = workbookPart.SharedStringTablePart;
                var values = sharedStringPart.SharedStringTable.Elements<SharedStringItem>().ToArray();

                // ToList: continuation sheets may be added while going through the sheets
                foreach (WorksheetPart worksheetpart in workbookPart.WorksheetParts.ToList())
                {
                    foreach (var sheetData in worksheetpart.Worksheet.Elements<SheetData>())
                    {
                        // reset accross sheets
                        tableTargets.Clear();

                        #region TextPopulate
                        foreach (var cell in sheetData.Descendants<Cell>())
                        {
                            if (cell.CellValue == null) continue;
                            if (cell.CellFormula != null)
                            {
                                // force recompute
                                cell.CellValue.Remove();
                            }
                            else if (cell.DataType != null && cell.DataType.Value == CellValues.SharedString)
                            {
                                var index = int.Parse(cell.CellValue.Text);
                                if (!values[index].InnerText.StartsWith(FLEXI_PREFIX)) continue;
                                string strBlockTypeAndName = values[index].InnerText.Substring(FLEXI_PREFIX.Length);

                                BlockConfiguration config = GetBlockConfiguration(strBlockTypeAndName);

                                if (TextBlock.IsMatching(config.Type))
                                {
                                    TextBlock instance = BlockHelper.GetAssociatedBlockInstance<TextBlock>(config.Name);
                                    if (instance != null)
                                    {
                                        SetCellValue(cell, instance.GetContent(reportData, config.Options));
                                    }
                                }
                                else if (TableBlock.IsMatching(config.Type))
                                {
                                    TableBlock instance = BlockHelper.GetAssociatedBlockInstance<TableBlock>(config.Name);
                                    if (instance != null)
                                    {
                                        tableTargets.Add(new TableInfo
                                        {
                                            cell = cell,
                                            table = instance.GetContent(reportData, config.Options)
                                        });
                                    }
                                }
                            }
                        }
                        #endregion TextPopulate


                        #region TablePopulate
                        var generatedRows = new List<GeneratedRows>();
                        var overflows = new List<GeneratedRows>(); // ends of the tables which don't fit in the sheet
                        foreach (var tableInfo in tableTargets)
                        {
                            var _finaleCell = tableInfo.cell;
                            var _finaleTable = tableInfo.table;

                            int intColumns = _finaleTable.NbColumns;
                            int firstColIdx = GetColumnNumber(GetColumnName(_finaleCell.CellReference.InnerText));
                            uint firstRowIdx = GetRowIndex(_finaleCell.CellReference.InnerText);

                            // only complete rows are written, and none if the table exceeds the columns of the sheet
                            int rowCount = intColumns > 0 && firstColIdx + intColumns - 1 <= MaxColumns ? _finaleTable.Data.Count() / intColumns : 0;
                            if (rowCount > 0)
                            {
                                var rows = new GeneratedRows { FirstRowIndex = firstRowIdx, FirstColumn = firstColIdx, Columns = intColumns, Count = rowCount, Table = _finaleTable };
                                // the rows below the table must still fit in the sheet once moved down
                                uint lastRowIndex = sheetData.Elements<Row>().Select(r => r.RowIndex?.Value ?? 0).DefaultIfEmpty().Max();
                                int capacity = Math.Max(0, _maxRowsPerSheet - (int)Math.Max(lastRowIndex, firstRowIdx - 1));
                                if (rowCount > capacity)
                                {
                                    rows.Count = capacity;
                                    overflows.Add(new GeneratedRows { FirstRowIndex = firstRowIdx, FirstColumn = firstColIdx, Columns = intColumns, Count = rowCount - capacity, SkippedRows = capacity, Table = _finaleTable });
                                }
                                if (rows.Count > 0)
                                {
                                    ReserveRows(firstRowIdx, rows.Count, worksheetpart);
                                    generatedRows.Add(rows);
                                }
                            }
                            _finaleCell.Parent.RemoveChild(_finaleCell);
                        }

                        if (generatedRows.Count > 0)
                        {
                            string sheetFile = fileName + "." + streamedSheets.Count + ".sheet.tmp";
                            WriteWorksheet(worksheetpart.Worksheet, generatedRows, sheetFile);
                            streamedSheets.Add(worksheetpart.Uri, sheetFile);
                        }

                        WorksheetPart previousPart = worksheetpart;
                        int sheetNumber = 2;
                        foreach (GeneratedRows overflow in overflows)
                        {
                            previousPart = AddContinuationSheets(workbookPart, worksheetpart, previousPart, overflow, fileName, streamedSheets, ref sheetNumber);
                        }

                        workbookPart.Workbook.Save();

                        #endregion TablePopulate
                    }
                }

            }

            ReplaceWorksheets(fileName, streamedSheets);
        }

        private static int _maxRowsPerSheet = 1048576; // last row of an Excel sheet

        /// <summary>
        /// Writes the rows of a table which exceed the limit of a sheet in new sheets, placed after the original one.
        /// Each of them starts with what is above the table in the original sheet, and with the headers of the table.
        /// </summary>
        /// <returns>The last sheet added</returns>
        private static WorksheetPart AddContinuationSheets(WorkbookPart workbookPart, WorksheetPart sourcePart, WorksheetPart previousPart,
            GeneratedRows overflow, string fileName, IDictionary<Uri, string> streamedSheets, ref int sheetNumber)
        {
            // FirstRowIndex is the row of the table in the original sheet: the rows above it have not moved
            uint tableRow = overflow.FirstRowIndex;
            List<Row> titleRows = sourcePart.Worksheet.GetFirstChild<SheetData>().Elements<Row>()
                .Where(r => r.RowIndex.Value > RowsPlaceholder && r.RowIndex.Value < tableRow).ToList();
            int headerRows = overflow.Table.HasColumnHeaders ? 1 : 0;
            int firstSheetRow = (int)tableRow + headerRows;
            int rowsPerSheet = Math.Max(1, _maxRowsPerSheet - firstSheetRow + 1);

            int end = overflow.SkippedRows + overflow.Count;
            for (int start = Math.Max(overflow.SkippedRows, headerRows); start < end; start += rowsPerSheet)
            {
                var generatedRows = new List<GeneratedRows>();
                if (headerRows > 0)
                {
                    generatedRows.Add(new GeneratedRows { FirstRowIndex = tableRow, FirstColumn = overflow.FirstColumn, Columns = overflow.Columns, Count = headerRows, Table = overflow.Table });
                }
                generatedRows.Add(new GeneratedRows
                {
                    FirstRowIndex = (uint)firstSheetRow, FirstColumn = overflow.FirstColumn, Columns = overflow.Columns,
                    Count = Math.Min(rowsPerSheet, end - start), SkippedRows = start, Table = overflow.Table
                });

                WorksheetPart part = workbookPart.AddNewPart<WorksheetPart>();
                part.Worksheet = CreateContinuationWorksheet(sourcePart.Worksheet, titleRows, generatedRows.Count);
                AddSheetAfter(workbookPart, previousPart, sourcePart, part, sheetNumber++);

                string sheetFile = fileName + "." + streamedSheets.Count + ".sheet.tmp";
                WriteWorksheet(part.Worksheet, generatedRows, sheetFile);
                streamedSheets.Add(part.Uri, sheetFile);
                previousPart = part;
            }
            return previousPart;
        }

        private static Worksheet CreateContinuationWorksheet(Worksheet source, IList<Row> titleRows, int tables)
        {
            var worksheet = new Worksheet();
            SheetFormatProperties format = source.GetFirstChild<SheetFormatProperties>();
            if (format != null) worksheet.Append(format.CloneNode(true));
            Columns columns = source.GetFirstChild<Columns>();
            if (columns != null) worksheet.Append(columns.CloneNode(true));
            var sheetData = new SheetData(titleRows.Select(r => r.CloneNode(true)));
            for (int i = 0; i < tables; i++)
            {
                sheetData.Append(new Row { RowIndex = RowsPlaceholder });
            }
            worksheet.Append(sheetData);
            return worksheet;
        }

        private static void AddSheetAfter(WorkbookPart workbookPart, WorksheetPart previousPart, WorksheetPart sourcePart, WorksheetPart newPart, int number)
        {
            Sheets sheets = workbookPart.Workbook.Sheets;
            List<Sheet> list = sheets.Elements<Sheet>().ToList();
            Sheet source = list.First(s => s.Id.Value == workbookPart.GetIdOfPart(sourcePart));
            Sheet previous = list.First(s => s.Id.Value == workbookPart.GetIdOfPart(previousPart));

            // a sheet name is unique and has 31 characters at most
            string name;
            do
            {
                string suffix = $" ({number++})";
                string baseName = source.Name.Value;
                name = baseName.Substring(0, Math.Min(baseName.Length, 31 - suffix.Length)) + suffix;
            } while (list.Any(s => string.Equals(s.Name.Value, name, StringComparison.OrdinalIgnoreCase)));

            // the names local to a sheet refer to it by its position
            int position = list.IndexOf(previous) + 1;
            foreach (DefinedName definedName in workbookPart.Workbook.DefinedNames?.Elements<DefinedName>() ?? Enumerable.Empty<DefinedName>())
            {
                if (definedName.LocalSheetId != null && definedName.LocalSheetId.Value >= position)
                {
                    definedName.LocalSheetId = definedName.LocalSheetId.Value + 1;
                }
            }

            sheets.InsertAfter(new Sheet { Name = name, SheetId = list.Max(s => s.SheetId.Value) + 1, Id = workbookPart.GetIdOfPart(newPart) }, previous);
        }

        // no row of a worksheet has this index: it marks where generated rows are to be written
        private const uint RowsPlaceholder = 0;

        private static void WriteWorksheet(Worksheet worksheet, IList<GeneratedRows> generatedRows, string targetFile)
        {
            // the placeholders are in the order of the tables
            int next = 0;
            using (XmlReader reader = XmlReader.Create(new StringReader(worksheet.OuterXml)))
            using (XmlWriter writer = XmlWriter.Create(targetFile, new XmlWriterSettings { Encoding = new UTF8Encoding(false) }))
            {
                writer.WriteStartDocument(true);
                reader.Read();
                while (!reader.EOF)
                {
                    switch (reader.NodeType)
                    {
                        case XmlNodeType.Element:
                            if (reader.LocalName == "row" && reader.GetAttribute("r") == RowsPlaceholder.ToString())
                            {
                                foreach (Row row in generatedRows[next++].Create())
                                {
                                    row.WriteTo(writer);
                                }
                                reader.Skip();
                                continue;
                            }
                            writer.WriteStartElement(reader.Prefix, reader.LocalName, reader.NamespaceURI);
                            bool isEmpty = reader.IsEmptyElement;
                            writer.WriteAttributes(reader, false);
                            if (isEmpty) writer.WriteEndElement();
                            break;
                        case XmlNodeType.EndElement:
                            writer.WriteFullEndElement();
                            break;
                        case XmlNodeType.Text:
                        case XmlNodeType.CDATA:
                            writer.WriteString(reader.Value);
                            break;
                        case XmlNodeType.Whitespace:
                        case XmlNodeType.SignificantWhitespace:
                            writer.WriteWhitespace(reader.Value);
                            break;
                    }
                    reader.Read();
                }
            }
        }

        private static void ReplaceWorksheets(string fileName, IDictionary<Uri, string> sheetFiles)
        {
            if (sheetFiles.Count == 0) return;
            using (SpreadsheetDocument workbook = SpreadsheetDocument.Open(fileName, true))
            {
                foreach (WorksheetPart worksheetPart in workbook.WorkbookPart.WorksheetParts)
                {
                    if (!sheetFiles.TryGetValue(worksheetPart.Uri, out string sheetFile)) continue;
                    using (FileStream content = File.OpenRead(sheetFile))
                    {
                        worksheetPart.FeedData(content);
                    }
                    File.Delete(sheetFile);
                }
            }
        }


        private const int MaxColumns = 16384; // last column of an Excel sheet: XFD

        private static string GetColumnLetters(int columnNumber)
        {
            string letters = string.Empty;
            for (int n = columnNumber; n > 0; n = (n - 1) / 26)
            {
                letters = (char)('A' + (n - 1) % 26) + letters;
            }
            return letters;
        }

        private static int GetColumnNumber(string columnLetters)
        {
            return columnLetters.ToUpperInvariant().Aggregate(0, (number, letter) => number * 26 + letter - 'A' + 1);
        }

        /// <summary>
        /// Makes room for consecutive generated rows, the first one at rowIndex: the existing rows, merged cells and
        /// hyperlinks which would be overlapped are moved down. A placeholder marks where the rows are to be written.
        /// </summary>
        private static void ReserveRows(uint rowIndex, int rowCount, WorksheetPart worksheetPart)
        {
            SheetData sheetData = worksheetPart.Worksheet.GetFirstChild<SheetData>();
            Row nextRow = sheetData.Elements<Row>().FirstOrDefault(r => r.RowIndex >= rowIndex);

            uint endIndex = rowIndex + (uint)rowCount; // first index after the new rows
            if (nextRow != null && nextRow.RowIndex.Value < endIndex)
            {
                uint firstMovedIndex = nextRow.RowIndex.Value;
                uint offset = endIndex - firstMovedIndex;
                ShiftRows(worksheetPart, firstMovedIndex, offset);
                UpdateMergedCellReferences(worksheetPart, firstMovedIndex, false, offset);
                UpdateHyperlinkReferences(worksheetPart, firstMovedIndex, false, offset);
            }

            sheetData.InsertBefore(new Row { RowIndex = RowsPlaceholder }, nextRow);
        }

        private static void ShiftRows(WorksheetPart worksheetPart, uint rowIndex, uint offset)
        {
            foreach (Row row in worksheetPart.Worksheet.Descendants<Row>().Where(r => r.RowIndex.Value >= rowIndex))
            {
                uint newIndex = row.RowIndex + offset;
                string curRowIndex = row.RowIndex.ToString();
                foreach (Cell cell in row.Elements<Cell>())
                {
                    cell.CellReference = new StringValue(cell.CellReference.Value.Replace(curRowIndex, newIndex.ToString()));
                }
                row.RowIndex = newIndex;
            }
        }

        private static void UpdateMergedCellReferences(WorksheetPart worksheetPart, uint rowIndex, bool isDeletedRow, uint offset)
        {
            if (!worksheetPart.Worksheet.Elements<MergeCells>().Any()) return;
            MergeCells mergeCells = worksheetPart.Worksheet.Elements<MergeCells>().FirstOrDefault();

            if (mergeCells == null) return;
            // Grab all the merged cells that have a merge cell row index reference equal to or greater than the row index passed in
            List<MergeCell> mergeCellsList = mergeCells.Elements<MergeCell>()
                .Where(r => r.Reference.HasValue &&
                            (GetRowIndex(r.Reference.Value.Split(':').ElementAt(0)) >= rowIndex ||
                             GetRowIndex(r.Reference.Value.Split(':').ElementAt(1)) >= rowIndex)).ToList();

            // Need to remove all merged cells that have a matching rowIndex when the row is deleted
            if (isDeletedRow)
            {
                List<MergeCell> mergeCellsToDelete = mergeCellsList.Where(r => GetRowIndex(r.Reference.Value.Split(':').ElementAt(0)) == rowIndex ||
                                                                               GetRowIndex(r.Reference.Value.Split(':').ElementAt(1)) == rowIndex).ToList();

                // Delete all the matching merged cells
                foreach (MergeCell cellToDelete in mergeCellsToDelete)
                {
                    cellToDelete.Remove();
                }

                // Update the list to contain all merged cells greater than the deleted row index
                mergeCellsList = mergeCells.Elements<MergeCell>()
                    .Where(r => r.Reference.HasValue &&
                                (GetRowIndex(r.Reference.Value.Split(':').ElementAt(0)) > rowIndex ||
                                 GetRowIndex(r.Reference.Value.Split(':').ElementAt(1)) > rowIndex)).ToList();
            }

            // Either increment or decrement the row index on the merged cell reference
            foreach (MergeCell mergeCell in mergeCellsList)
            {
                string[] cellReference = mergeCell.Reference.Value.Split(':');

                if (GetRowIndex(cellReference.ElementAt(0)) >= rowIndex)
                {
                    string columnName = GetColumnName(cellReference.ElementAt(0));
                    cellReference[0] = isDeletedRow ? columnName + (GetRowIndex(cellReference.ElementAt(0)) - 1) : columnName + (GetRowIndex(cellReference.ElementAt(0)) + offset);
                }

                if (GetRowIndex(cellReference.ElementAt(1)) >= rowIndex)
                {
                    string columnName = GetColumnName(cellReference.ElementAt(1));
                    cellReference[1] = isDeletedRow ? columnName + (GetRowIndex(cellReference.ElementAt(1)) - 1) : columnName + (GetRowIndex(cellReference.ElementAt(1)) + offset);
                }

                mergeCell.Reference = new StringValue(cellReference[0] + ":" + cellReference[1]);
            }
        }

        private static void UpdateHyperlinkReferences(WorksheetPart worksheetPart, uint rowIndex, bool isDeletedRow, uint offset)
        {
            Hyperlinks hyperlinks = worksheetPart.Worksheet.Elements<Hyperlinks>().FirstOrDefault();

            if (hyperlinks == null) return;
            foreach (Hyperlink hyperlink in hyperlinks.Elements<Hyperlink>().ToList())
            {
                var hyperlinkRowIndexMatch = Regex.Match(hyperlink.Reference.Value, "[0-9]+");
                if (!hyperlinkRowIndexMatch.Success || !uint.TryParse(hyperlinkRowIndexMatch.Value, out uint hyperlinkRowIndex) || hyperlinkRowIndex < rowIndex) continue;
                // if being deleted, hyperlink needs to be removed or moved up
                if (isDeletedRow)
                {
                    // if hyperlink is on the row being removed, remove it
                    if (hyperlinkRowIndex == rowIndex)
                    {
                        hyperlink.Remove();
                    }
                    // else hyperlink needs to be moved up a row
                    else
                    {
                        hyperlink.Reference.Value = hyperlink.Reference.Value.Replace(hyperlinkRowIndexMatch.Value, (hyperlinkRowIndex - 1).ToString());

                    }
                }
                // else row is being inserted, move hyperlink down
                else
                {
                    hyperlink.Reference.Value = hyperlink.Reference.Value.Replace(hyperlinkRowIndexMatch.Value, (hyperlinkRowIndex + offset).ToString());
                }
            }

            // Remove the hyperlinks collection if none remain
            if (!hyperlinks.Elements<Hyperlink>().Any())
            {
                hyperlinks.Remove();
            }
        }

        public static string IncrementCellReference(string reference, CellReferencePartEnum cellRefPart)
        {
            string newReference = reference;

            if (cellRefPart == CellReferencePartEnum.None || string.IsNullOrEmpty(reference)) return newReference;

            string[] parts = Regex.Split(reference, "([A-Z]+)");

            if (cellRefPart == CellReferencePartEnum.Column || cellRefPart == CellReferencePartEnum.Both)
            {
                List<char> col = parts[1].ToCharArray().ToList();
                bool needsIncrement = true;
                int index = col.Count - 1;

                do
                {
                    // increment the last letter
                    col[index] = Letters[Letters.IndexOf(col[index]) + 1];

                    // if it is the last letter, then we need to roll it over to 'A'
                    if (col[index] == Letters[Letters.Count - 1])
                    {
                        col[index] = Letters[0];
                    }
                    else
                    {
                        needsIncrement = false;
                    }

                } while (needsIncrement && --index >= 0);

                // If true, then we need to add another letter to the mix. Initial value was something like "ZZ"
                if (needsIncrement)
                {
                    col.Add(Letters[0]);
                }

                parts[1] = new string(col.ToArray());
            }

            if (cellRefPart == CellReferencePartEnum.Row || cellRefPart == CellReferencePartEnum.Both)
            {
                // Increment the row number. A reference is invalid without this componenet, so we assume it will always be present.
                parts[2] = (int.Parse(parts[2]) + 1).ToString();
            }

            newReference = parts[1] + parts[2];

            return newReference;
        }



        private static string GetColumnName(string cellName)
        {
            // Create a regular expression to match the column name portion of the cell name.
            Regex regex = new Regex("[A-Za-z]+");
            Match match = regex.Match(cellName);

            return match.Value;
        }

        public enum CellReferencePartEnum
        {
            None,
            Column,
            Row,
            Both
        }

        protected static List<char> Letters = new List<char> { 'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'V', 'W', 'X', 'Y', 'Z', ' ' };

        public static uint GetRowIndex(string cellReference)
        {
            // Create a regular expression to match the row index portion the cell name.
            Regex regex = new Regex(@"\d+");
            Match match = regex.Match(cellReference);

            return uint.Parse(match.Value);
        }

        #endregion METHODS
    }
}
