using System.IO;

namespace MethodJumper
{
    /// <summary>
    /// Data model: represents one entry from the VS Error List.
    /// </summary>
    public class ErrorInfo
    {
        /// <summary>Error / Warning / Message</summary>
        public string Level { get; set; }

        public string Description { get; set; }

        /// <summary>1-based line number (0 when the item has no source location).</summary>
        public int Line { get; set; }

        /// <summary>1-based column number.</summary>
        public int Column { get; set; }

        /// <summary>Full path of the file the error belongs to (may be empty).</summary>
        public string FileName { get; set; }

        public string Project { get; set; }

        /// <summary>File name only, for compact display in the list.</summary>
        public string FileNameShort =>
            string.IsNullOrEmpty(FileName) ? string.Empty : Path.GetFileName(FileName);

        /// <summary>True when this entry points at a real source location we can navigate to.</summary>
        public bool HasLocation => !string.IsNullOrEmpty(FileName) && Line > 0;
    }
}
