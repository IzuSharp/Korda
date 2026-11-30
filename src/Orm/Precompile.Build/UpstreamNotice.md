# Compiler and build task attribution

The precompile build integration follows EF Core 11.0.0's separate-process build task and generated-file inventory mechanisms. The Korda SDK targets capture compiler inputs before CoreCompile. The private host binds source metadata, and the task replaces verified files under a build-lifetime lease. The lease, schema ownership, protocol and cache tests are in tests/Orm/Precompile/Build. [OptimizeDbContext](https://github.com/dotnet/efcore/blob/9e685c7a52d1a344d133a3d370e458db97417b3f/src/EFCore.Tasks/Tasks/OptimizeDbContext.cs), [OperationTaskBase](https://github.com/dotnet/efcore/blob/9e685c7a52d1a344d133a3d370e458db97417b3f/src/EFCore.Tasks/Tasks/Internal/OperationTaskBase.cs), [SDK targets](https://github.com/dotnet/efcore/blob/9e685c7a52d1a344d133a3d370e458db97417b3f/src/EFCore.Tasks/buildTransitive/Microsoft.EntityFrameworkCore.Tasks.targets).

The compiler frontend adapts the terminal syntax filter and semantic verification of EF Core QueryLocator. Korda resolves the declaring assembly, documentation ID and signature before lowering an operation. The symbol, evaluation and rewrite fixtures are in tests/Orm/Precompile/Frontend and Emission. [QueryLocator](https://github.com/dotnet/efcore/blob/9e685c7a52d1a344d133a3d370e458db97417b3f/src/EFCore.Design/Query/Internal/QueryLocator.cs).

The MIT License (MIT)

Copyright (c) .NET Foundation and Contributors

All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
