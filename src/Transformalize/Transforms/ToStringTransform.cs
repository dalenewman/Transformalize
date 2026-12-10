#region license
// Transformalize
// Configurable Extract, Transform, and Load
// Copyright 2013-2026 Dale Newman
//  
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//   
//       http://www.apache.org/licenses/LICENSE-2.0
//   
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
#endregion
using System;
using System.Collections.Generic;
using Transformalize.Configuration;
using Transformalize.Contracts;

namespace Transformalize.Transforms {
    public class ToStringTransform : BaseTransform {
        private readonly Field _input;
        private readonly Func<object, string> _toString;

        public ToStringTransform(IContext context = null) : base(context, "string") {
            if (IsMissingContext()) {
                return;
            }
            
            _input = SingleInput();
            var format = Context.Operation.Format;

            if (string.IsNullOrEmpty(format)) {
                _toString = value => value?.ToString();
            } else {
                _toString = value => value switch {
                    byte[] bytes => Utility.BytesToHexViaLookup32(bytes),
                    IFormattable formattable => formattable.ToString(format, null),
                    _ => value?.ToString()
                };
            }
        }

        public override IRow Operate(IRow row) {
            row[Context.Field] = _toString(row[_input]);

            return row;
        }

        public override IEnumerable<OperationSignature> GetSignatures() {
            yield return new OperationSignature("tostring") {
                Parameters = new List<OperationParameter> {
                    new OperationParameter("format")
                }
            };
        }

    }
}