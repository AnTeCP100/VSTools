namespace MethodJumper
{
    /// <summary>
    /// Data model: represents a member (method/constructor/property) in the current file.
    /// </summary>
    public class MethodInfo
    {
        public string Name { get; set; }

        /// <summary>Method / Constructor / Property</summary>
        public string Kind { get; set; }

        /// <summary>1-based line number</summary>
        public int Line { get; set; }

        public string ContainingType { get; set; }
    }
}
