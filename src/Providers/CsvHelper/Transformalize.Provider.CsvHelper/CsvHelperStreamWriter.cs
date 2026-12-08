using CsvHelper;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Transformalize.Context;
using Transformalize.Contracts;
using System.Threading;
using System.Threading.Tasks;

namespace Transformalize.Providers.CsvHelper {

   public class CsvHelperStreamWriter : CsvHelperWriterBase, IWrite, IDisposable {

      private readonly OutputContext _context;
      private readonly StreamWriter _streamWriter;
      private readonly bool _ownsStreamWriter;
      private CsvWriter _csv;

      public CsvHelperStreamWriter(OutputContext context, StreamWriter streamWriter) : this(context, streamWriter, true) {
      }

      public CsvHelperStreamWriter(OutputContext context, StreamWriter streamWriter, bool ownsStreamWriter) : base(context) {
         _context = context;
         _streamWriter = streamWriter;
         _ownsStreamWriter = ownsStreamWriter;
      }

      public void Write(IEnumerable<IRow> rows) {

         // The async methods stage rows in memory and never need a CsvWriter over the destination
         // stream. Create it only for the synchronous path and leave the underlying StreamWriter
         // open so its ownership can be handled explicitly.
         var csv = _csv ??= CreateWriter(_streamWriter);

         if (_context.Connection.Header == Constants.DefaultSetting) {
            WriteRecord(_streamWriter, csv);
         }

         foreach (var row in rows) {
            WriteRecord(_streamWriter, csv, row);
            _context.Entity.Inserts++;
            Flush(_streamWriter, csv);
         }

         Flush(_streamWriter, csv);

      }

      public void Dispose() {
         try {
            _csv?.Dispose();
         } finally {
            if (_ownsStreamWriter) {
               _streamWriter.Dispose();
            }
         }
      }


      public async Task WriteAsync(IAsyncEnumerable<IRow> rows, CancellationToken token = default) {

         // Stage one record at a time so CsvHelper's synchronous writes only touch memory.
         var sb = new StringBuilder();
         using var writer = new StringWriter(sb);
         using var csv = CreateWriter(writer);

         token.ThrowIfCancellationRequested();
         if (_context.Connection.Header == Constants.DefaultSetting) {
            WriteRecord(writer, csv);
            csv?.Flush();
            await _streamWriter.WriteAsync(sb.ToString()).ConfigureAwait(false);
            sb.Clear();
         }

         await foreach (var row in rows.WithCancellation(token).ConfigureAwait(false)) {
            token.ThrowIfCancellationRequested();
            WriteRecord(writer, csv, row);
            _context.Entity.Inserts++;
            csv?.Flush();
            await _streamWriter.WriteAsync(sb.ToString()).ConfigureAwait(false);
            sb.Clear();
         }

         await _streamWriter.FlushAsync().ConfigureAwait(false);
      }

      private CsvWriter CreateWriter(TextWriter writer) =>
         CsvDialectReader.IsSupportedByCsvHelper(Delimiter, Config.Quote) ? CsvWriter.Create(writer, Config, leaveOpen: true) : null;

      private void WriteRecord(TextWriter writer, CsvWriter csv, IRow row = null) {
         var first = true;
         void WriteField(string value) {
            if (csv != null) {
               // Preserve v33's blank line for a record consisting of one empty field.
               if (_context.OutputFields.Length != 1 || !string.IsNullOrEmpty(value)) csv.WriteField(value);
            } else {
               if (!first) writer.Write(Delimiter);
               first = false;
               WriteDelimitedField(writer, value);
            }
         }

         if (row == null) {
            WriteHeader(WriteField);
         } else {
            WriteRow(WriteField, row);
         }

         if (csv != null && csv.FieldCount != 0) {
            csv.EndRecord();
         } else {
            csv?.Flush();
            writer.Write(Config.NewLine);
         }
      }

      // CsvHelper's writer cannot emit multi-character delimiters or a non-ASCII quote.
      private void WriteDelimitedField(TextWriter writer, string value) {
         if (string.IsNullOrEmpty(value)) return;
         var quote = Config.Quote;
         if (value[0] == ' ' || value[value.Length - 1] == ' ' || value.IndexOf(quote) >= 0
            || value.IndexOf('\r') >= 0 || value.IndexOf('\n') >= 0 || value.IndexOf(Delimiter, StringComparison.Ordinal) >= 0) {
            var quoteText = quote.ToString();
            writer.Write(quote);
            writer.Write(value.Replace(quoteText, new string(quote, 2)));
            writer.Write(quote);
         } else {
            writer.Write(value);
         }
      }

      private static void Flush(TextWriter writer, CsvWriter csv) {
         if (csv == null) {
            writer.Flush();
         } else {
            csv.Flush();
         }
      }
   }
}
