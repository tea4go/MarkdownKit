using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Json5.Parsing
{
    /// <summary>
    /// Converts a stream of JSON5 tokens into a <see cref="Json5Value"/>.
    /// </summary>
    class Json5Parser
    {
        private Json5Lexer lexer;
        private State state;
        private Json5Value root;
        private Stack<Json5Container> stack;
        private Json5Container currentContainer;
        private bool finished;

        /// <summary>
        /// Constructs a new <see cref="Json5Parser"/> using a<see cref="TextReader"/>.
        /// </summary>
        /// <param name="reader">The reader that reads JSON5 text.</param>
        public Json5Parser(TextReader reader)
        {
            this.lexer = new Json5Lexer(reader);
        }

        /// <summary>
        /// Parses a single JSON5 value and verifies that nothing but whitespace and comments follows it.
        /// </summary>
        /// <returns>A <see cref="Json5Value"/>.</returns>
        public Json5Value Parse()
        {
            return this.ParseInternal(false);
        }

        /// <summary>
        /// Parses the next top-level JSON5 value from the stream, returning immediately once that value is complete
        /// without consuming any of the following input.
        /// </summary>
        /// <returns>A <see cref="Json5Value"/>, or <c>null</c> if the end of the input has been reached.</returns>
        public Json5Value ParseNext()
        {
            if (this.finished)
                return null;

            Json5Value value = this.ParseInternal(true);
            if (value == null)
                this.finished = true;

            return value;
        }

        private Json5Value ParseInternal(bool stopAtEnd)
        {
            this.state = State.Value;
            this.root = null;
            this.stack = new Stack<Json5Container>();
            this.currentContainer = null;

            string key = null;
            Json5Token token = this.lexer.Read();

            if (stopAtEnd && token.Type == Json5TokenType.Eof)
                return null;

        dispatch:
            switch (this.state)
            {
                case State.Value:
                    switch (token.Type)
                    {
                        case Json5TokenType.String:
                            this.Add(new Json5String(token.String), key);
                            goto advance;

                        case Json5TokenType.Number:
                            // Keep the original text so that values such as 0x10, +2 or -0 round-trip unchanged.
                            this.Add(new Json5Number(token.Input, token.Number), key);
                            goto advance;

                        case Json5TokenType.Punctuator:
                            switch (token.Character)
                            {
                                case '[':
                                    this.Add(new Json5Array(), key);
                                    goto advance;

                                case '{':
                                    this.Add(new Json5Object(), key);
                                    goto advance;
                            }

                            throw UnexpectedToken(token);

                        case Json5TokenType.Identifier:
                            // Since these are literal tokens, check token.Input
                            // instead of token.String. Whereas `true` and `\x74rue`
                            // are both valid identifiers that represent the same
                            // thing, only `true` is a boolean literal.
                            switch (token.Input)
                            {
                                case "true":
                                    this.Add(new Json5Boolean(true), key);
                                    goto advance;

                                case "false":
                                    this.Add(new Json5Boolean(false), key);
                                    goto advance;

                                case "null":
                                    this.Add(Json5Value.Null, key);
                                    goto advance;

                                case "Infinity":
                                    this.Add(new Json5Number(token.Input, double.PositiveInfinity), key);
                                    goto advance;

                                case "NaN":
                                    this.Add(new Json5Number(token.Input, double.NaN), key);
                                    goto advance;
                            }

                            break;
                    }

                    break;

                case State.BeforeArrayElement:
                    if (token.Type == Json5TokenType.Punctuator && token.Character == ']')
                    {
                        this.Pop();
                        goto advance;
                    }

                    this.state = State.Value;
                    goto dispatch;

                case State.AfterArrayElement:
                    if (token.Type == Json5TokenType.Punctuator)
                    {
                        switch (token.Character)
                        {
                            case ',':
                                this.state = State.BeforeArrayElement;
                                goto advance;

                            case ']':
                                this.Pop();
                                goto advance;
                        }
                    }

                    break;

                case State.BeforeObjectKey:
                    switch (token.Type)
                    {
                        case Json5TokenType.Punctuator:
                            if (token.Character == '}')
                            {
                                this.Pop();
                                goto advance;
                            }

                            break;

                        case Json5TokenType.Identifier:
                            // All identifiers are valid as keys
                            // even if they are literals like
                            // `true`, `null`, or `Infinity`.
                            key = token.String;
                            this.state = State.AfterObjectKey;
                            goto advance;

                        case Json5TokenType.String:
                            // Backtick-delimited raw strings are values only; they are not valid object keys.
                            if (token.IsRawString)
                                throw UnexpectedToken(token);

                            key = token.String;
                            this.state = State.AfterObjectKey;
                            goto advance;
                    }

                    break;

                case State.AfterObjectKey:
                    if (token.Type != Json5TokenType.Punctuator || token.Character != ':')
                        break;

                    this.state = State.Value;
                    goto advance;

                case State.AfterObjectValue:
                    if (token.Type == Json5TokenType.Punctuator)
                    {
                        switch (token.Character)
                        {
                            case ',':
                                this.state = State.BeforeObjectKey;
                                goto advance;

                            case '}':
                                this.Pop();
                                goto advance;
                        }
                    }

                    break;

                case State.End:
                    if (token.Type == Json5TokenType.Eof)
                        return this.root;

                    break;
            }

            throw UnexpectedToken(token);

        advance:
            if (this.state == State.End && stopAtEnd)
                return this.root;

            token = this.lexer.Read();
            goto dispatch;
        }

        /// <summary>
        /// Pushes a container onto the stack of open containers.
        /// </summary>
        /// <param name="container">The container to push onto the stack of open containers.</param>
        /// <remarks>This also sets the current container and changes the state of the parser if appropriate.</remarks>
        void Push(Json5Container container)
        {
            this.stack.Push(container);
            this.currentContainer = container;

            if (this.currentContainer is Json5Array)
                this.state = State.BeforeArrayElement;
            else
                this.state = State.BeforeObjectKey;
        }

        /// <summary>
        /// Pops a container off the stack of open containers, sets the current container, and resets the state of the
        /// parser.
        /// </summary>
        /// <remarks>This also sets the current container and resets the state of the parser.</remarks>
        void Pop()
        {
            this.stack.Pop();
            // Stack<T> 的枚举顺序是栈顶→栈底，LastOrDefault 取到的是最外层容器，
            // 三层嵌套（对象→数组→对象）弹出内层后会回到根容器，后续 token 全部错位。
            this.currentContainer = this.stack.Count > 0 ? this.stack.Peek() : null;
            this.ResetState();
        }

        /// <summary>
        /// Adds a value to the current container, and uses the given key if the current container is an object.
        /// </summary>
        /// <param name="value">The value to add to the current container.</param>
        /// <param name="key">The key to use if the current container is an object.</param>
        /// <remarks>This also pushes <paramref name="value"/> onto the stack of open containers if
        /// <paramref name="value"/> is a container; otherwise, it reset the state of the parser.</remarks>
        void Add(Json5Value value, string key)
        {
            if (this.root == null)
                this.root = value;

            if (this.currentContainer is Json5Array)
                ((Json5Array)this.currentContainer).Add(value);
            else if (this.currentContainer is Json5Object)
                ((Json5Object)this.currentContainer)[key] = value;

            if (value is Json5Container)
                this.Push((Json5Container)value);
            else
                this.ResetState();
        }

        /// <summary>
        /// Resets the state of the parser based on the current container.
        /// </summary>
        void ResetState()
        {
            if (this.currentContainer == null)
                this.state = State.End;
            else if (this.currentContainer is Json5Array)
                this.state = State.AfterArrayElement;
            else
                this.state = State.AfterObjectValue;
        }

        /// <summary>
        /// Returns a <see cref="SyntaxError"/> for an unexpected token.
        /// </summary>
        /// <param name="token">The unexpected token.</param>
        /// <returns>A <see cref="SyntaxError"/> for <paramref name="token"/>.</returns>
        Exception UnexpectedToken(Json5Token token)
        {
            if (token.Type == Json5TokenType.Eof)
                return new Json5UnexpectedEndOfInputException(token.Line, token.Column);

            return new Json5UnexpectedInputException(token.Input, token.Line, token.Column);
        }

        /// <summary>
        /// Represents a state that a <see cref="Json5Parser"/> is in.
        /// </summary>
        enum State
        {
            BeforeArrayElement,
            AfterArrayElement,
            BeforeObjectKey,
            AfterObjectKey,
            AfterObjectValue,
            Value,
            End,
        }
    }
}
