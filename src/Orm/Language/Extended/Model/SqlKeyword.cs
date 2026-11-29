namespace Korda.Orm;

/// <summary>An immutable SQL grammar token supplied by a declared operation.</summary>
public sealed class SqlKeyword
{
    /// <summary>The canonical grammar spelling.</summary>
    public string Text { get; }
    internal SqlKeyword(string text)=>Text=text;
    /// <summary>The canonical grammar spelling.</summary>
    public override string ToString()=>Text;
}
