using System.Runtime.CompilerServices;
using CsvHelper;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Transformalize.Configuration;
using Transformalize.Context;
using Transformalize.Contracts;
using Transformalize.Extensions;
using Transformalize.Transforms;
using System.Threading;
using System.Threading.Tasks;

namespace Transformalize.Providers.CsvHelper {

   public class CsvHelperStreamReader : IRead {

      private readonly InputContext _context;
      private readonly IRowFactory _rowFactory;
      private readonly List<ITransform> _transforms = new List<ITransform>();
      private readonly StreamReader _streamReader;

      public CsvHelperStreamReader(InputContext context, StreamReader streamReader, IRowFactory rowFactory) {
         _context = context;
         _streamReader = streamReader;
         _rowFactory = rowFactory;

         foreach (var field in context.Entity.Fields.Where(f => f.Input && f.Type != "string" && (!f.Transforms.Any() || f.Transforms.First().Method != "convert"))) {
            _transforms.Add(new ConvertTransform(new PipelineContext(context.Logger, context.Process, context.Entity, field, new Operation { Method = "convert" })));
         }
      }

      public IEnumerable<IRow> Read() {
         return _transforms.Aggregate(PreRead(), (rows, transform) => transform.Operate(rows));
      }

      public IAsyncEnumerable<IRow> ReadAsync(CancellationToken token = default) {
         return _transforms.Aggregate(PreReadAsync(token), (rows, transform) => transform.OperateAsync(rows, token));
      }

      private async IAsyncEnumerable<IRow> PreReadAsync([EnumeratorCancellation] CancellationToken token) {

         using var ownedReader = _streamReader;
         token.ThrowIfCancellationRequested();
         _context.Debug(() => "Reading file stream asynchronously.");

         token.ThrowIfCancellationRequested();
         var ignoreFirstLines = _context.Connection.Start > 1 ? _context.Connection.Start - 1 : _context.Connection.Start;

         var start = _context.Connection.Start;
         var end = 0;
         if (_context.Entity.IsPageRequest()) {
            start += (_context.Entity.Page * _context.Entity.Size) - _context.Entity.Size;
            end = start + _context.Entity.Size;
         }

         var current = _context.Connection.Start;
         using var csv = CreateReader(out var dialect);
         while (await csv.ReadAsync(token).ConfigureAwait(false)) {
            token.ThrowIfCancellationRequested();
            if (EndsInSkippedLines(csv, ignoreFirstLines)) {
               continue;
            }

            if (end == 0 || current.Between(start, end)) {
               var row = CreateRow(csv, dialect);
               ++_context.Entity.Hits;
               yield return row;
            }
            ++current;
            if (current == end) {
               break;
            }
         }
      }

      private IEnumerable<IRow> PreRead() {

         using var ownedReader = _streamReader;
         _context.Debug(() => "Reading file stream.");

         var ignoreFirstLines = _context.Connection.Start > 1 ? _context.Connection.Start - 1 : _context.Connection.Start;

         var start = _context.Connection.Start;
         var end = 0;
         if (_context.Entity.IsPageRequest()) {
            start += (_context.Entity.Page * _context.Entity.Size) - _context.Entity.Size;
            end = start + _context.Entity.Size;
         }

         var current = _context.Connection.Start;

         using var csv = CreateReader(out var dialect);
         while (csv.Read()) {
            if (EndsInSkippedLines(csv, ignoreFirstLines)) {
               continue;
            }

            if (end == 0 || current.Between(start, end)) {
               yield return CreateRow(csv, dialect);
               ++_context.Entity.Hits;
            }
            ++current;
            if (current == end) {
               break;
            }
         }
      }

      private CsvReader CreateReader(out CsvDialectReader dialect) {
         var connection = _context.Connection;
         var delimiter = string.IsNullOrEmpty(connection.Delimiter) ? "," : connection.Delimiter;
         var quote = string.IsNullOrEmpty(connection.TextQualifier) ? '"' : connection.TextQualifier[0];
         dialect = CsvDialectReader.IsSupportedByCsvHelper(delimiter, quote) ? null : new CsvDialectReader(_streamReader, delimiter, quote);
         var options = new CsvReaderOptions {
            BufferSize = 4096,
            HasHeader = false,
            DetectSeparatorHint = false,
            Separator = dialect == null ? delimiter[0] : CsvDialectReader.Separator,
            Quote = dialect == null ? quote : CsvDialectReader.Quote,
            TrackLineNumbers = connection.Start > 0,
            MissingField = CsvMissingFieldHandling.Throw,
            MalformedData = string.Equals(connection.ErrorMode, "IgnoreAndContinue", System.StringComparison.OrdinalIgnoreCase)
               ? CsvMalformedDataHandling.Recover
               : CsvMalformedDataHandling.Throw
         };
         return CsvReader.Create((TextReader)dialect ?? _streamReader, options, leaveOpen: true);
      }

      private IRow CreateRow(CsvReader csv, CsvDialectReader dialect) {
         var row = _rowFactory.Create();
         for (var i = 0; i < _context.InputFields.Length; i++) {
            var value = csv.GetString(i);
            row[_context.InputFields[i]] = dialect == null || string.IsNullOrEmpty(value) ? value : dialect.Decode(value);
         }
         return row;
      }

      private static bool EndsInSkippedLines(CsvReader csv, int skippedLines) {
         if (skippedLines <= 0 || csv.LineNumber > skippedLines) return false;

         // CsvHelper 33 reported the record's final physical line. V34 reports its first.
         var line = csv.LineNumber;
         var record = csv.RawRecord;
         for (var i = 0; i < record.Length; i++) {
            if (record[i] == '\r' || (record[i] == '\n' && (i == 0 || record[i - 1] != '\r'))) {
               if (++line > skippedLines) return false;
            }
         }
         return true;
      }
   }
}
