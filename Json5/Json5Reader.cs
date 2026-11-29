using System.Collections.Generic;
using System.IO;

namespace Json5
{
    using Parsing;

    /// <summary>
    /// Reads a sequence of top-level JSON5 values from a stream, one at a time.
    /// </summary>
    /// <remarks>
    /// Unlike <see cref="Json5.Parse(string)"/>, which requires the whole text to contain exactly one value,
    /// a <see cref="Json5Reader"/> allows multiple whitespace- or comment-separated values, which is useful for
    /// newline-delimited JSON5 and similar formats.
    /// </remarks>
    public class Json5Reader
    {
        private readonly Json5Parser parser;

        public Json5Reader(string text) : this(new StringReader(text)) { }

        public Json5Reader(TextReader reader)
        {
            this.parser = new Json5Parser(reader);
        }

        /// <summary>
        /// Reads the next top-level value, throwing if there are no more values.
        /// </summary>
        /// <returns>The next <see cref="Json5Value"/>.</returns>
        public Json5Value Read()
        {
            Json5Value value;
            if (!this.TryRead(out value))
                throw new Json5UnexpectedEndOfInputException(1, 1);

            return value;
        }

        /// <summary>
        /// Tries to read the next top-level value.
        /// </summary>
        /// <param name="value">The next value, or <c>null</c> if the end of the input has been reached.</param>
        /// <returns><c>true</c> if a value was read; otherwise, <c>false</c>.</returns>
        public bool TryRead(out Json5Value value)
        {
            value = this.parser.ParseNext();
            return value != null;
        }

        /// <summary>
        /// Reads all remaining top-level values.
        /// </summary>
        /// <returns>The remaining values.</returns>
        public IEnumerable<Json5Value> ReadAll()
        {
            Json5Value value;
            while (this.TryRead(out value))
                yield return value;
        }
    }
}
