using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GlassScript.Language.Syntax;

namespace GlassScript.Language.Analysis
{
    // Generates Soufflé Datalog facts for control-flow graphs and reaching definitions.
    // Facts:
    //   node(N, Kind, StartLine, StartCol, EndLine, EndCol).
    //   edge(FromN, ToN).
    //   def(Var, N).
    //   use(Var, N).
    //   param(Var, N).
    //   ret(N).  // return statement node
    // The IDs (N) are stable within a single generation run.
    public sealed class DataLogFactGenerator : SourceVisitor
    {
        private readonly StringBuilder _facts = new StringBuilder();
        private int _nextId = 1;
        private readonly Dictionary<SyntaxNode, int> _ids = new Dictionary<SyntaxNode, int>();

        // Maintain a simple stack of the last node in the current sequence to connect edges.
        private readonly Stack<int> _sequenceTail = new Stack<int>();

        public string Generate(SourceDocument doc)
        {
            _facts.Clear();
            _ids.Clear();
            _nextId = 1;
            _sequenceTail.Clear();

            Visit(doc);
            return _facts.ToString();
        }

        private int Id(SyntaxNode node)
        {
            if (node == null) return 0;
            if (_ids.TryGetValue(node, out var id)) return id;
            id = _nextId++;
            _ids[node] = id;
            var s = node.Span.Start; var e = node.Span.End;
            Append($"node({id}, \"{node.Kind}\", {s.Line}, {s.Column}, {e.Line}, {e.Column}).\n");
            return id;
        }

        private void Append(string text) => _facts.Append(text);

        private void Edge(SyntaxNode from, SyntaxNode to)
        {
            if (from == null || to == null) return;
            Append($"edge({Id(from)}, {Id(to)}).\n");
        }

        private void SeqConnect(SyntaxNode next)
        {
            var nextId = Id(next);
            if (_sequenceTail.Count > 0)
            {
                var tail = _sequenceTail.Pop();
                Append($"edge({tail}, {nextId}).\n");
            }
            _sequenceTail.Push(nextId);
        }

        // Use base Visit(SyntaxNode) dispatch; no override needed.

        protected override void VisitBlock(BlockStatement statement)
        {
            var blockId = Id(statement);
            // Enter new sequence
            _sequenceTail.Push(blockId);
            foreach (var child in statement.Contents)
            {
                SeqConnect(child);
                if (child is ReturnStatement ret)
                {
                    Append($"ret({Id(ret)}).\n");
                    if (ret.Value != null)
                    {
                        Edge(ret, ret.Value);
                        Visit(ret.Value);
                    }
                }
                else
                {
                    Visit(child);
                }
            }
            // Exit sequence
            if (_sequenceTail.Count > 0 && _sequenceTail.Peek() == blockId)
            {
                _sequenceTail.Pop();
            }
        }

        protected override void VisitVariable(VariableDeclaration variableDeclaration)
        {
            var id = Id(variableDeclaration);
            Append($"def(\"{variableDeclaration.Name}\", {id}).\n");
            if (variableDeclaration.Value != null)
            {
                Edge(variableDeclaration, variableDeclaration.Value);
                Visit(variableDeclaration.Value);
            }
        }

        protected override void VisitIdentifier(IdentifierExpression expression)
        {
            Append($"use(\"{expression.Identifier}\", {Id(expression)}).\n");
        }

        protected override void VisitIf(IfStatement statement)
        {
            var ifId = Id(statement);
            // condition
            Edge(statement, statement.Predicate);
            Visit(statement.Predicate);
            // edges: if -> then block, if -> else block (if present)
            if (statement.Body != null)
            {
                // After evaluating predicate, flow can go to then
                Edge(statement.Predicate, statement.Body);
                Visit(statement.Body);
            }
            if (statement.ElseStatement != null)
            {
                // After evaluating predicate, flow can go to else
                Edge(statement.Predicate, statement.ElseStatement);
                Visit(statement.ElseStatement);
            }
        }

        protected override void VisitElse(ElseStatement statement)
        {
            var id = Id(statement);
            if (statement.Body != null)
            {
                Edge(statement, statement.Body);
                Visit(statement.Body);
            }
        }

        protected override void VisitWhile(WhileStatement statement)
        {
            var wId = Id(statement);
            // condition
            Edge(statement, statement.Predicate);
            Visit(statement.Predicate);
            // while -> body
            if (statement.Body != null)
            {
                Edge(statement, statement.Body);
                Visit(statement.Body);
                // loop back edge body -> while
                Append($"edge({Id(statement.Body)}, {wId}).\n");
                // do-while: predicate evaluated after body
                if (statement.IsDoWhile)
                {
                    Edge(statement.Body, statement.Predicate);
                }
            }
        }

        protected override void VisitFor(ForStatement statement)
        {
            var fId = Id(statement);
            if (statement.Initialization != null)
            {
                Edge(statement, statement.Initialization);
                Visit(statement.Initialization);
            }
            if (statement.Condition != null)
            {
                Edge(statement, statement.Condition);
                Visit(statement.Condition);
            }
            if (statement.Body != null)
            {
                Edge(statement, statement.Body);
                Visit(statement.Body);
            }
            if (statement.Increment != null)
            {
                Edge(statement, statement.Increment);
                Visit(statement.Increment);
            }
        }

        protected override void VisitSwitch(SwitchStatement statement)
        {
            var sId = Id(statement);
            foreach (var c in statement.Cases)
            {
                Edge(statement, c);
                Visit(c);
            }
        }

        protected override void VisitCase(CaseStatement statement)
        {
            var id = Id(statement);
            foreach (var cond in statement.Cases)
            {
                Visit(cond);
            }
            foreach (var node in statement.Body)
            {
                SeqConnect(node);
                Visit(node);
            }
        }

        protected override void VisitMethod(MethodDeclaration methodDeclaration)
        {
            var mid = Id(methodDeclaration);
            foreach (var p in methodDeclaration.Parameters)
            {
                Append($"param(\"{p.Name}\", {mid}).\n");
            }
            if (methodDeclaration.Body != null)
            {
                Edge(methodDeclaration, methodDeclaration.Body);
                Visit(methodDeclaration.Body);
            }
        }

        // Note: Return statements are handled in VisitBlock for fact emission.

        protected override void VisitAssignment(BinaryExpression expression)
        {
            var assignId = Id(expression);
            // Connect to target and value to expose structure in CFG facts
            if (expression.Left != null)
            {
                Edge(expression, expression.Left);
                // If target is an identifier, emit def at the assignment site
                if (expression.Left is IdentifierExpression lid)
                {
                    Append($"def(\"{lid.Identifier}\", {assignId}).\n");
                }
                Visit(expression.Left);
            }
            if (expression.Right != null)
            {
                Edge(expression, expression.Right);
                Visit(expression.Right);
            }
        }

        // Binary is dispatched by SourceVisitor via VisitArithmetic/VisitAssignment/VisitLogical/VisitBitwise.

        protected override void VisitConstant(ConstantExpression expression)
        {
            Id(expression); // record node
        }

        protected override void VisitLambda(LambdaExpression expression)
        {
            var id = Id(expression);
            foreach (var p in expression.Parameters)
            {
                Append($"param(\"{p.Name}\", {id}).\n");
            }
            if (expression.Body != null)
            {
                Visit(expression.Body);
            }
        }

        protected override void VisitMethodCall(MethodCallExpression expression)
        {
            var id = Id(expression);
            Visit(expression.Reference);
            foreach (var arg in expression.Arguments)
            {
                Visit(arg);
            }
        }

        protected override void VisitReference(ReferenceExpression expression)
        {
            Id(expression);
            foreach (var part in expression.References)
            {
                Visit(part);
            }
        }

        protected override void VisitNew(NewExpression expression)
        {
            var id = Id(expression);
            Visit(expression.Reference);
            foreach (var a in expression.Arguments)
            {
                Visit(a);
            }
        }

        protected override void VisitBreak(BreakStatement statement)
        {
            Id(statement);
        }

        protected override void VisitContinue(ContinueStatement statement)
        {
            Id(statement);
        }

        protected override void VisitEmpty(EmptyStatement statement)
        {
            Id(statement);
        }

        // Implement remaining abstract methods with minimal traversal/facts
        protected override void VisitArithmetic(BinaryExpression expression)
        {
            Id(expression);
            Visit(expression.Left);
            Visit(expression.Right);
        }

        protected override void VisitArrayAccess(ArrayAccessExpression expression)
        {
            Id(expression);
            Visit(expression.Reference);
            foreach (var arg in expression.Arguments) Visit(arg);
        }

        protected override void VisitBitwise(BinaryExpression expression)
        {
            Id(expression);
            Visit(expression.Left);
            Visit(expression.Right);
        }

        protected override void VisitClass(ClassDeclaration classDeclaration)
        {
            Id(classDeclaration);
            foreach (var f in classDeclaration.Fields) Visit(f);
            foreach (var c in classDeclaration.Constructors) Visit(c);
            foreach (var p in classDeclaration.Properties) Visit(p);
            foreach (var m in classDeclaration.Methods) Visit(m);
        }

        protected override void VisitConstructor(ConstructorDeclaration constructorDeclaration)
        {
            Id(constructorDeclaration);
            foreach (var p in constructorDeclaration.Parameters)
            {
                Append($"param(\"{p.Name}\", {Id(constructorDeclaration)}).\n");
            }
            if (constructorDeclaration.Body != null)
            {
                Edge(constructorDeclaration, constructorDeclaration.Body);
                Visit(constructorDeclaration.Body);
            }
        }

        protected override void VisitField(FieldDeclaration fieldDeclaration)
        {
            Id(fieldDeclaration);
            if (fieldDeclaration.DefaultValue != null) Visit(fieldDeclaration.DefaultValue);
        }

        protected override void VisitLogical(BinaryExpression expression)
        {
            Id(expression);
            Visit(expression.Left);
            Visit(expression.Right);
        }

        protected override void VisitParameter(ParameterDeclaration parameterDeclaration)
        {
            Id(parameterDeclaration);
        }

        protected override void VisitProperty(PropertyDeclaration propertyDeclaration)
        {
            Id(propertyDeclaration);
            if (propertyDeclaration.GetMethod != null) Visit(propertyDeclaration.GetMethod);
            if (propertyDeclaration.SetMethod != null) Visit(propertyDeclaration.SetMethod);
        }

        protected override void VisitUnary(UnaryExpression expression)
        {
            Id(expression);
            Visit(expression.Argument);
        }
    }
}
