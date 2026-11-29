using System.IO;

namespace Json5.Parsing
{
    class Json5TextReader
    {
        private TextReader reader;
        private bool previousWasCarriageReturn;

        public Json5TextReader(TextReader reader)
        {
            this.reader = reader;
        }

        public int Line { get; private set; } = 1;

        public int Column { get; private set; } = 1;

        public int Read()
        {
            int r = this.reader.Read();

            if (r == '\r')
            {
                this.Line++;
                this.Column = 1;
                this.previousWasCarriageReturn = true;
            }
            else if (r == '\n')
            {
                // A "\r\n" pair counts as a single line break.
                if (!this.previousWasCarriageReturn)
                {
                    this.Line++;
                    this.Column = 1;
                }

                this.previousWasCarriageReturn = false;
            }
            else if (r == 0x2028 || r == 0x2029)
            {
                this.Line++;
                this.Column = 1;
                this.previousWasCarriageReturn = false;
            }
            else if (r >= 0)
            {
                this.Column++;
                this.previousWasCarriageReturn = false;
            }

            return r;
        }

        public int Peek()
        {
            return this.reader.Peek();
        }
    }
}
