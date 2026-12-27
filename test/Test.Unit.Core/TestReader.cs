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
using System.Collections.Generic;
using Transformalize.Contracts;
using System.Threading;
using Transformalize.Extensions;

namespace Tests {
    public class TestReader : IRead {
        public List<IRow> Data { get; }

        public TestReader(List<IRow> rows) {
            Data = rows;
        }

        public IEnumerable<IRow> Read() {
            return Data;
        }

        public IAsyncEnumerable<IRow> ReadAsync(CancellationToken token = default) => Data.AsAsyncEnumerable(token);
    }
}