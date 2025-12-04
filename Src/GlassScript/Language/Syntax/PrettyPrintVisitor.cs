using System;
using System.Text;

namespace GlassScript.Language.Syntax
{
    public sealed class PrettyPrintVisitor : SourceVisitor
    {
        private readonly StringBuilder _sb = new StringBuilder();
        private int _indent;

        public override string ToString() => _sb.ToString();

        private void WriteLine(string text)
        {
            _sb.Append(' ', _indent * 2);
            _sb.AppendLine(text);
        }

        private void Indent(Action action)
        {
            _indent++;
            try { action(); }
            finally { _indent--; }
        }

        private static string SpanString(SourceSpan span)
        {
            var s = span.Start; var e = span.End;
            return $"[{s.Line}:{s.Column}-{e.Line}:{e.Column}]";
        }

        private void WriteHeader(string title, SyntaxNode node, string? details = null)
        {
            if (!string.IsNullOrEmpty(details))
            {
                WriteLine($"{title} {details} {SpanString(node.Span)}");
            }
            else
            {
                WriteLine($"{title} {SpanString(node.Span)}");
            }
        }

        protected override void VisitArithmetic(BinaryExpression expression)
        {
            WriteHeader("Arithmetic", expression, expression.Operator.ToString());
            Indent(() => { Visit(expression.Left); Visit(expression.Right); });
        }

        protected override void VisitArrayAccess(ArrayAccessExpression expression)
        {
            WriteHeader("ArrayAccess", expression);
            Indent(() =>
            {
                WriteLine("Target:");
                Indent(() => Visit(expression.Reference));
                WriteLine("Indices:");
                Indent(() => { foreach (var idx in expression.Arguments) Visit(idx); });
            });
        }

        protected override void VisitAssignment(BinaryExpression expression)
        {
            WriteHeader("Assignment", expression, expression.Operator.ToString());
            Indent(() =>
            {
                WriteLine("Target:");
                Indent(() =>
                {
                    if (expression.Left is IdentifierExpression id)
                    {
                        WriteHeader("Variable Reference", id, id.Identifier);
                    }
                    else
                    {
                        Visit(expression.Left);
                    }
                });
                WriteLine("Value:");
                Indent(() => Visit(expression.Right));
            });
        }

        protected override void VisitBitwise(BinaryExpression expression)
        {
            WriteHeader("Bitwise", expression, expression.Operator.ToString());
            Indent(() =>
            {
                WriteLine("Left:");
                Indent(() => Visit(expression.Left));
                WriteLine("Right:");
                Indent(() => Visit(expression.Right));
            });
        }

        protected override void VisitBlock(BlockStatement statement)
        {
            WriteHeader("Block", statement);
            Indent(() =>
            {
                foreach (var child in statement.Contents)
                {
                    if (child.Kind == SyntaxKind.ReturnStatement)
                    {
                        var ret = child as ReturnStatement;
                        WriteHeader("Return", ret);
                        if (ret.Value != null)
                        {
                            Indent(() => Visit(ret.Value));
                        }
                    }
                    else if (child.Catagory == SyntaxCatagory.Expression)
                    {
                        WriteLine("Expression Statement:");
                        Indent(() => Visit(child as Expression));
                    }
                    else
                    {
                        Visit(child);
                    }
                }
            });
        }

        protected override void VisitBreak(BreakStatement statement) => WriteHeader("Break", statement);

        protected override void VisitCase(CaseStatement statement)
        {
            WriteHeader("Case", statement);
            Indent(() =>
            {
                WriteLine("Conditions:");
                Indent(() => { foreach (var cond in statement.Cases) Visit(cond); });
                WriteLine("Body:");
                Indent(() => { foreach (var node in statement.Body) Visit(node); });
            });
        }

        protected override void VisitClass(ClassDeclaration classDeclaration)
        {
            WriteHeader("Class", classDeclaration, classDeclaration.Name);
            Indent(() =>
            {
                foreach (var f in classDeclaration.Fields) Visit(f);
                foreach (var c in classDeclaration.Constructors) Visit(c);
                foreach (var p in classDeclaration.Properties) Visit(p);
                foreach (var m in classDeclaration.Methods) Visit(m);
            });
        }

        protected override void VisitConstant(ConstantExpression expression) => WriteHeader("Const", expression, $"{expression.Kind}: {expression.Value}");

        protected override void VisitConstructor(ConstructorDeclaration constructorDeclaration)
        {
            WriteHeader("Constructor", constructorDeclaration, constructorDeclaration.Name);
            Indent(() =>
            {
                WriteLine("Params:");
                Indent(() => { foreach (var p in constructorDeclaration.Parameters) Visit(p); });
                WriteLine("Body:");
                Indent(() => Visit(constructorDeclaration.Body));
            });
        }

        protected override void VisitContinue(ContinueStatement statement) => WriteHeader("Continue", statement);

        protected override void VisitElse(ElseStatement statement)
        {
            WriteHeader("Else", statement);
            Indent(() => Visit(statement.Body));
        }

        protected override void VisitEmpty(EmptyStatement statement) => WriteHeader("Empty", statement);

        protected override void VisitField(FieldDeclaration fieldDeclaration)
        {
            WriteHeader("Field", fieldDeclaration, $"{fieldDeclaration.Type} {fieldDeclaration.Name}");
            if (fieldDeclaration.DefaultValue != null)
            {
                Indent(() => { WriteLine("Default:"); Indent(() => Visit(fieldDeclaration.DefaultValue)); });
            }
        }

        protected override void VisitFor(ForStatement statement)
        {
            WriteHeader("For", statement);
            Indent(() =>
            {
                if (statement.Initialization != null)
                {
                    WriteLine("Init:");
                    Indent(() => Visit(statement.Initialization));
                }
                WriteLine("Predicate:");
                Indent(() => Visit(statement.Condition));
                if (statement.Increment != null)
                {
                    WriteLine("Iterator:");
                    Indent(() => Visit(statement.Increment));
                }
                WriteLine("Body:");
                Indent(() => Visit(statement.Body));
            });
        }

        protected override void VisitIdentifier(IdentifierExpression expression) => WriteHeader("Id", expression, expression.Identifier);

        protected override void VisitIf(IfStatement statement)
        {
            WriteHeader("If", statement);
            Indent(() =>
            {
                WriteLine("Predicate:");
                Indent(() => Visit(statement.Predicate));
                WriteLine("Then:");
                Indent(() => Visit(statement.Body));
                if (statement.ElseStatement != null)
                {
                    WriteLine("Else:");
                    Indent(() => Visit(statement.ElseStatement.Body));
                }
            });
        }

        protected override void VisitLambda(LambdaExpression expression)
        {
            WriteHeader("Lambda", expression);
            Indent(() =>
            {
                WriteLine("Params:");
                Indent(() => { foreach (var p in expression.Parameters) Visit(p); });
                WriteLine("Body:");
                Indent(() => Visit(expression.Body));
            });
        }

        protected override void VisitLogical(BinaryExpression expression)
        {
            WriteHeader("Logical", expression, expression.Operator.ToString());
            Indent(() =>
            {
                WriteLine("Left:");
                Indent(() => Visit(expression.Left));
                WriteLine("Right:");
                Indent(() => Visit(expression.Right));
            });
        }

        protected override void VisitMethod(MethodDeclaration methodDeclaration)
        {
            WriteHeader("Function Name:", methodDeclaration, methodDeclaration.Name);
            Indent(() =>
            {
                foreach (var p in methodDeclaration.Parameters)
                {
                    Visit(p);
                }
                Visit(methodDeclaration.Body);
            });
        }

        protected override void VisitMethodCall(MethodCallExpression expression)
        {
            WriteHeader("Call", expression);
            Indent(() =>
            {
                WriteLine("Target:");
                Indent(() => Visit(expression.Reference));
                WriteLine("Args:");
                Indent(() => { foreach (var a in expression.Arguments) Visit(a); });
            });
        }

        protected override void VisitNew(NewExpression expression)
        {
            WriteHeader("New", expression);
            Indent(() =>
            {
                WriteLine("Target:");
                Indent(() => Visit(expression.Reference));
                WriteLine("Args:");
                Indent(() => { foreach (var a in expression.Arguments) Visit(a); });
            });
        }

        protected override void VisitParameter(ParameterDeclaration parameterDeclaration) => WriteHeader("Param", parameterDeclaration, $"{parameterDeclaration.Type} {parameterDeclaration.Name}");

        protected override void VisitProperty(PropertyDeclaration propertyDeclaration)
        {
            WriteHeader("Property", propertyDeclaration, $"{propertyDeclaration.Type} {propertyDeclaration.Name}");
            Indent(() =>
            {
                if (propertyDeclaration.GetMethod != null)
                {
                    WriteLine("Get:");
                    Indent(() => Visit(propertyDeclaration.GetMethod));
                }
                if (propertyDeclaration.SetMethod != null)
                {
                    WriteLine("Set:");
                    Indent(() => Visit(propertyDeclaration.SetMethod));
                }
            });
        }

        protected override void VisitReference(ReferenceExpression expression)
        {
            WriteHeader("Ref", expression);
            Indent(() =>
            {
                foreach (var part in expression.References)
                    Visit(part);
            });
        }

        protected override void VisitSwitch(SwitchStatement statement)
        {
            WriteHeader("Switch", statement);
            Indent(() =>
            {
                foreach (var c in statement.Cases) Visit(c);
            });
        }

        protected override void VisitUnary(UnaryExpression expression)
        {
            WriteHeader("Unary", expression, expression.Operator.ToString());
            Indent(() => Visit(expression.Argument));
        }

        protected override void VisitVariable(VariableDeclaration variableDeclaration)
        {
            WriteHeader("Var", variableDeclaration, $"{variableDeclaration.Type} {variableDeclaration.Name}");
            if (variableDeclaration.Value != null)
            {
                Indent(() => { WriteLine("Value:"); Indent(() => Visit(variableDeclaration.Value)); });
            }
        }

        protected override void VisitWhile(WhileStatement statement)
        {
            WriteHeader(statement.IsDoWhile ? "DoWhile" : "While", statement);
            Indent(() =>
            {
                WriteLine("Predicate:");
                Indent(() => Visit(statement.Predicate));
                WriteLine("Body:");
                Indent(() => Visit(statement.Body));
            });
        }

        // No override for Return: handled in VisitBlock without modifying base visitor.
    }
}
