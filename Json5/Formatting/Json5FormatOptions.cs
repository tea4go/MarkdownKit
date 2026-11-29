namespace Json5
{
    /// <summary>
    /// Options that control how <see cref="JsonFormatter"/> and <see cref="Json5Formatter"/> lay out their output.
    /// </summary>
    public sealed class Json5FormatOptions
    {
        /// <summary>
        /// Gets or sets the number of indentation characters per level. A value of 0 (or less) produces compact,
        /// single-line output.
        /// </summary>
        public int IndentWidth { get; set; } = 2;

        /// <summary>
        /// Gets or sets the character used for indentation (for example a space or a tab).
        /// </summary>
        public char IndentChar { get; set; } = ' ';
    }
}
