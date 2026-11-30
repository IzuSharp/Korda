using Korda.Orm.Execution;
using System.Runtime.CompilerServices;

if (RuntimeFeature.IsDynamicCodeSupported)
    throw new Exception("Native execution required.");
if (RegistrationEvidence.Row != 1 || RegistrationEvidence.Raw != 1)
    throw new Exception("A producer registrar was not rooted.");
Console.WriteLine("Native row and Raw registrar roots passed.");
