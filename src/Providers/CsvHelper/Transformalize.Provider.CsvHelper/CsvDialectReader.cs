using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Transformalize.Providers.CsvHelper {
   // CsvHelper 34 accepts one ASCII separator and quote. Translate other dialects
   // in bounded chunks while retaining the caller's StreamReader and its encoding.
   internal sealed class CsvDialectReader : TextReader {
      public const char Separator = '\u001f';
      public const char Quote = '"';
      private const char Escape = '\u001e';
      private const int BufferSize = 4096;

      private readonly TextReader _reader;
      private readonly string _delimiter;
      private readonly char _quote;
      private readonly char[] _input;
      private readonly StringBuilder _output = new StringBuilder(BufferSize);
      private int _inputOffset, _inputLength, _outputOffset;
      private bool _endOfInput, _quoted;
      private bool _fieldStart = true;

      public CsvDialectReader(TextReader reader, string delimiter, char quote) {
         _reader = reader;
         _delimiter = delimiter;
         _quote = quote;
         _input = new char[BufferSize + delimiter.Length];
      }

      public static bool IsSupportedByCsvHelper(string delimiter, char quote) =>
         delimiter.Length == 1 && delimiter[0] <= 127 && quote <= 127;

      public override int Read(char[] buffer, int index, int count) {
         if (count == 0) return 0;
         while (_outputOffset == _output.Length && !_endOfInput) {
            CompactInput();
            Translate(_reader.Read(_input, _inputLength, BufferSize));
         }
         return CopyOutput(buffer, index, count);
      }

      public override async Task<int> ReadAsync(char[] buffer, int index, int count) {
         if (count == 0) return 0;
         while (_outputOffset == _output.Length && !_endOfInput) {
            CompactInput();
            Translate(await _reader.ReadAsync(_input, _inputLength, BufferSize).ConfigureAwait(false));
         }
         return CopyOutput(buffer, index, count);
      }

      private void CompactInput() {
         _inputLength -= _inputOffset;
         Array.Copy(_input, _inputOffset, _input, 0, _inputLength);
         _inputOffset = 0;
      }

      private int CopyOutput(char[] buffer, int index, int count) {
         var copied = Math.Min(count, _output.Length - _outputOffset);
         _output.CopyTo(_outputOffset, buffer, index, copied);
         _outputOffset += copied;
         return copied;
      }

      private void Translate(int read) {
         _endOfInput = read == 0;
         _inputLength += read;
         _output.Clear();
         _outputOffset = 0;

         while (_inputOffset < _inputLength) {
            var current = _input[_inputOffset];
            var remaining = _inputLength - _inputOffset;

            if (!_quoted && current == _delimiter[0]) {
               if (remaining < _delimiter.Length && !_endOfInput) break;
               if (remaining >= _delimiter.Length && _input.AsSpan(_inputOffset, _delimiter.Length).SequenceEqual(_delimiter.AsSpan())) {
                  _output.Append(Separator);
                  _inputOffset += _delimiter.Length;
                  _fieldStart = true;
                  continue;
               }
            }

            if (current == _quote) {
               if (_quoted && remaining == 1 && !_endOfInput) break;
               if (_quoted && remaining > 1 && _input[_inputOffset + 1] == _quote) {
                  _output.Append(Quote, 2);
                  _inputOffset += 2;
                  continue;
               }
               _quoted = !_quoted && _fieldStart;
               _output.Append(Quote);
            } else if (current == Escape || current == Separator || current == Quote) {
               // Keep literal control characters and ASCII quotes intact in returned fields.
               _output.Append(Escape).Append(current == Escape ? 'e' : current == Separator ? 's' : 'q');
            } else {
               _output.Append(current);
            }

            _fieldStart = !_quoted && (current == '\r' || current == '\n');
            _inputOffset++;
         }
      }

      public string Decode(string value) {
         if (value.IndexOf(Escape) < 0) return _quote == Quote ? value : value.Replace(Quote, _quote);

         var result = new StringBuilder(value.Length);
         for (var i = 0; i < value.Length; i++) {
            var current = value[i];
            if (current == Escape) {
               current = value[++i] switch {
                  'e' => Escape,
                  's' => Separator,
                  _ => Quote
               };
            } else if (current == Quote) {
               current = _quote;
            }
            result.Append(current);
         }
         return result.ToString();
      }
   }
}
