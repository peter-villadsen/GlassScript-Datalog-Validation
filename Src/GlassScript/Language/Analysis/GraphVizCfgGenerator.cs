using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using GraphVizNet;
using GlassScript.Language.Syntax;

namespace GlassScript.Language.Analysis
{
    // Generates GraphViz DOT for CFG using similar traversal as DataLogFactGenerator
    public sealed class GraphVizCfgGenerator : SourceVisitor
    {
        private readonly StringBuilder _dot = new StringBuilder();
        private int _nextId = 1;
        private readonly System.Collections.Generic.Dictionary<SyntaxNode, int> _ids = new System.Collections.Generic.Dictionary<SyntaxNode, int>();
        private SyntaxNode? _currentMethodExit;
        private readonly System.Collections.Generic.Dictionary<BlockStatement, SyntaxNode> _blockLast = new System.Collections.Generic.Dictionary<BlockStatement, SyntaxNode>();
        private SourceCode? _sourceCode;
        private bool _includeSourceText = true;

        public string Generate(SourceDocument doc, bool includeSourceText = true)
        {
            _dot.Clear();
            _ids.Clear();
            _nextId = 1;
            _sourceCode = doc.SourceCode;
            _includeSourceText = includeSourceText;
            _dot.AppendLine("digraph CFG {");
            _dot.AppendLine("  node [shape=box,fontname=Consolas];");
            Visit(doc);
            _dot.AppendLine("}");
            return _dot.ToString();
        }
        
        public bool GeneratePng(SourceDocument doc, string outputPath, bool includeSourceText = true)
        {
            try
            {
                // Generate the DOT content
                var dotContent = Generate(doc, includeSourceText);
                
                // Use GraphVizNet to render to PNG without requiring GraphViz installation
                var graphViz = new GraphViz();
                var image = graphViz.LayoutAndRenderDotGraph(dotContent, "png");
                
                File.WriteAllBytes(outputPath, image);
                
                return true;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error generating PNG: {ex.Message}");
                Console.Error.WriteLine($"Stack trace: {ex.StackTrace}");
                return false;
            }
        }

        private int Id(SyntaxNode node)
        {
            if (_ids.TryGetValue(node, out var id)) return id;
            id = _nextId++;
            _ids[node] = id;
            var s = node.Span.Start; var e = node.Span.End;
            var title = (node is SyntheticNode sn) ? sn.Label : node.Kind.ToString();
            var label = title;
            
            // Add source text if enabled and available
            if (_includeSourceText && _sourceCode != null && !(node is SyntheticNode))
            {
                try
                {
                    var text = _sourceCode.GetSpan(node.Span);
                    // Escape quotes and newlines for DOT format
                    text = text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");
                    // Truncate if too long
                    if (text.Length > 40)
                    {
                        text = text.Substring(0, 37) + "...";
                    }
                    label = $"{title}\\n{text}";
                }
                catch
                {
                    // If we can't get the source text, just use the title
                }
            }
            
            label += $"\\n[{s.Line}:{s.Column}-{e.Line}:{e.Column}]";
            _dot.AppendLine($"  n{id} [label=\"{label}\"]; ");
            return id;
        }

        private void Edge(SyntaxNode? from, SyntaxNode? to, string? lbl = null)
        {
            if (from == null || to == null) return;
            var extra = string.IsNullOrEmpty(lbl) ? "" : $" [label=\"{lbl}\"]";
            _dot.AppendLine($"  n{Id(from)} -> n{Id(to)}{extra};");
        }

        protected override void VisitBlock(BlockStatement statement)
        {
            var last = (SyntaxNode)statement; // start from block
            var lastBranches = new System.Collections.Generic.List<SyntaxNode>(); // for multi-path statements
            
            foreach (var child in statement.Contents)
            {
                if (child is ReturnStatement ret)
                {
                    // Return value must be evaluated BEFORE the return
                    if (ret.Value != null)
                    {
                        if (lastBranches.Count > 0)
                        {
                            foreach (var br in lastBranches) Edge(br, ret.Value);
                            lastBranches.Clear();
                        }
                        else
                        {
                            Edge(last, ret.Value);
                        }
                        Visit(ret.Value);
                        Edge(ret.Value, ret, "retval");
                    }
                    else
                    {
                        if (lastBranches.Count > 0)
                        {
                            foreach (var br in lastBranches) Edge(br, ret);
                            lastBranches.Clear();
                        }
                        else
                        {
                            Edge(last, ret);
                        }
                    }
                    // Record the return node
                    Id(ret);
                    // Connect return directly to method exit if available
                    if (_currentMethodExit != null)
                    {
                        Edge(ret, _currentMethodExit, "ret");
                    }
                    last = ret;
                }
                else if (child is IfStatement ifStmt)
                {
                    // For if statements: last -> predicate -> then/else branches
                    if (lastBranches.Count > 0)
                    {
                        foreach (var br in lastBranches) Edge(br, ifStmt.Predicate);
                        lastBranches.Clear();
                    }
                    else
                    {
                        Edge(last, ifStmt.Predicate);
                    }
                    Visit(ifStmt);
                    
                    // Collect exit points from both branches
                    lastBranches.Clear();
                    if (ifStmt.Body != null && _blockLast.TryGetValue(ifStmt.Body, out var thenLast) && thenLast != null)
                    {
                        lastBranches.Add(thenLast);
                    }
                    if (ifStmt.ElseStatement?.Body != null && _blockLast.TryGetValue(ifStmt.ElseStatement.Body, out var elseLast) && elseLast != null)
                    {
                        lastBranches.Add(elseLast);
                    }
                    // If no explicit branches found, use the if statement itself
                    if (lastBranches.Count == 0)
                    {
                        last = ifStmt;
                    }
                }
                else if (child is WhileStatement whileStmt)
                {
                    if (lastBranches.Count > 0)
                    {
                        foreach (var br in lastBranches) Edge(br, whileStmt.Predicate);
                        lastBranches.Clear();
                    }
                    else
                    {
                        Edge(last, whileStmt.Predicate);
                    }
                    Visit(whileStmt);
                    last = whileStmt;
                }
                else if (child is VariableDeclaration varDecl)
                {
                    // Variable initializer must be evaluated BEFORE the declaration
                    if (varDecl.Value != null)
                    {
                        if (lastBranches.Count > 0)
                        {
                            foreach (var br in lastBranches) Edge(br, varDecl.Value);
                            lastBranches.Clear();
                        }
                        else
                        {
                            Edge(last, varDecl.Value);
                        }
                        Visit(varDecl.Value);
                        Edge(varDecl.Value, varDecl, "init");
                    }
                    else
                    {
                        if (lastBranches.Count > 0)
                        {
                            foreach (var br in lastBranches) Edge(br, varDecl);
                            lastBranches.Clear();
                        }
                        else
                        {
                            Edge(last, varDecl);
                        }
                    }
                    Id(varDecl);
                    last = varDecl;
                }
                else if (child.Catagory == SyntaxCatagory.Expression)
                {
                    // Expression statement: evaluate the expression, then move to next
                    if (lastBranches.Count > 0)
                    {
                        foreach (var br in lastBranches) Edge(br, child);
                        lastBranches.Clear();
                    }
                    else
                    {
                        Edge(last, child);
                    }
                    Visit(child as Expression);
                    last = child;
                }
                else
                {
                    if (lastBranches.Count > 0)
                    {
                        foreach (var br in lastBranches) Edge(br, child);
                        lastBranches.Clear();
                    }
                    else
                    {
                        Edge(last, child);
                    }
                    Visit(child);
                    last = child;
                }
            }
            
            // Remember last statement(s) in this block
            if (lastBranches.Count > 0)
            {
                // If we have pending branches, they are the exits
                _blockLast[statement] = lastBranches[0]; // Pick first for now; ideally handle multiple
            }
            else
            {
                _blockLast[statement] = last == (SyntaxNode)statement ? null : last;
            }
        }

        protected override void VisitIf(IfStatement statement)
        {
            // predicate -> if statement -> then/else branches
            // VisitBlock handles edge to predicate from previous statement
            Id(statement);
            
            // Edge from if statement to predicate (must evaluate condition first)
            Edge(statement, statement.Predicate, "eval-cond");
            Visit(statement.Predicate);
            
            // Edge from predicate to branches
            if (statement.Body != null)
            {
                Edge(statement.Predicate, statement.Body, "then");
                Visit(statement.Body);
            }
            if (statement.ElseStatement != null)
            {
                Edge(statement.Predicate, statement.ElseStatement.Body, "else");
                Visit(statement.ElseStatement.Body);
            }
        }

        protected override void VisitElse(ElseStatement statement)
        {
            // ElseStatement is now bypassed in VisitIf, but keep this for completeness
            Id(statement);
            if (statement.Body != null)
            {
                Visit(statement.Body);
            }
        }

        protected override void VisitWhile(WhileStatement statement)
        {
            // Don't create edges here - VisitBlock handles edge to predicate
            Id(statement);
            Visit(statement.Predicate);
            if (statement.Body != null)
            {
                Edge(statement.Predicate, statement.Body, "loop-body");
                Visit(statement.Body);
                // Loop back edge from last statement in body to predicate
                if (_blockLast.TryGetValue(statement.Body, out var bodyLast) && bodyLast != null)
                {
                    Edge(bodyLast, statement.Predicate, "loop-back");
                }
                if (statement.IsDoWhile)
                {
                    // do-while evaluates predicate after body
                    Edge(bodyLast ?? statement.Body, statement.Predicate, "do-while");
                }
            }
        }

        protected override void VisitFor(ForStatement statement)
        {
            if (statement.Initialization != null) Visit(statement.Initialization);
            if (statement.Condition != null) Visit(statement.Condition);
            if (statement.Body != null)
            {
                Edge(statement, statement.Body);
                Visit(statement.Body);
            }
            if (statement.Increment != null) Visit(statement.Increment);
        }

        protected override void VisitSwitch(SwitchStatement statement)
        {
            foreach (var c in statement.Cases)
            {
                Edge(statement, c);
                Visit(c);
            }
        }

        protected override void VisitCase(CaseStatement statement)
        {
            foreach (var cond in statement.Cases) Visit(cond);
            foreach (var node in statement.Body)
            {
                Edge(statement, node);
                Visit(node);
            }
        }

        protected override void VisitMethod(MethodDeclaration methodDeclaration)
        {
            // Create explicit entry and exit nodes for the method
            var entry = new SyntheticNode(methodDeclaration.Span, methodDeclaration, "entry");
            var exit = new SyntheticNode(methodDeclaration.Span, methodDeclaration, "exit");
            Id(entry);
            Id(exit);
            _currentMethodExit = exit;

            if (methodDeclaration.Body != null)
            {
                Edge(entry, methodDeclaration.Body, "entry");
                Visit(methodDeclaration.Body);
                // Fallthrough to exit from the last statement in the body (if any)
                if (_blockLast.TryGetValue(methodDeclaration.Body, out var tail) && tail != null)
                {
                    Edge(tail, exit, "exit");
                }
                else
                {
                    // Empty body: entry goes to exit
                    Edge(entry, exit, "exit");
                }
            }
            else
            {
                // No body, connect entry to exit
                Edge(entry, exit);
            }
            _currentMethodExit = null;
        }

        protected override void VisitBreak(BreakStatement statement) { Id(statement); }
        protected override void VisitContinue(ContinueStatement statement) { Id(statement); }
        protected override void VisitEmpty(EmptyStatement statement) { Id(statement); }

        protected override void VisitVariable(VariableDeclaration variableDeclaration) 
        { 
            Id(variableDeclaration); 
            if (variableDeclaration.Value != null) 
            {
                Edge(variableDeclaration, variableDeclaration.Value);
                Visit(variableDeclaration.Value); 
            }
        }
        
        protected override void VisitIdentifier(IdentifierExpression expression) 
        { 
            Id(expression); 
        }
        
        protected override void VisitAssignment(BinaryExpression expression) 
        { 
            Id(expression); 
            if (expression.Left != null)
            {
                Edge(expression, expression.Left);
                Visit(expression.Left); 
            }
            if (expression.Right != null)
            {
                Edge(expression, expression.Right);
                Visit(expression.Right);
            }
        }
        
        protected override void VisitArithmetic(BinaryExpression expression) 
        { 
            Id(expression); 
            if (expression.Left != null)
            {
                Edge(expression, expression.Left);
                Visit(expression.Left); 
            }
            if (expression.Right != null)
            {
                Edge(expression.Left, expression.Right);
                Visit(expression.Right);
            }
        }
        
        protected override void VisitBitwise(BinaryExpression expression) 
        { 
            Id(expression); 
            if (expression.Left != null)
            {
                Edge(expression, expression.Left);
                Visit(expression.Left); 
            }
            if (expression.Right != null)
            {
                Edge(expression.Left, expression.Right);
                Visit(expression.Right);
            }
        }
        
        protected override void VisitLogical(BinaryExpression expression) 
        { 
            Id(expression); 
            if (expression.Left != null)
            {
                Edge(expression, expression.Left, "eval-left");
                Visit(expression.Left); 
            }
            if (expression.Right != null)
            {
                // Short-circuit: right only evaluated conditionally
                Edge(expression.Left, expression.Right, "short-circuit");
                Visit(expression.Right);
            }
        }
        protected override void VisitConstant(ConstantExpression expression) 
        { 
            Id(expression); 
        }
        
        protected override void VisitLambda(LambdaExpression expression) 
        { 
            Id(expression); 
            if (expression.Body != null) 
            {
                Edge(expression, expression.Body);
                Visit(expression.Body); 
            }
        }
        
        protected override void VisitMethodCall(MethodCallExpression expression) 
        { 
            Id(expression); 
            
            // Model evaluation order: method_call -> reference -> arg1 -> arg2 -> ...
            Edge(expression, expression.Reference, "call");
            Visit(expression.Reference); 
            
            // Arguments evaluated left-to-right
            SyntaxNode? prev = expression.Reference;
            foreach (var arg in expression.Arguments) 
            {
                if (prev != null)
                {
                    Edge(prev, arg, "arg");
                }
                Visit(arg);
                prev = arg;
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
            Id(expression); 
            
            // Model evaluation order: new -> type_reference -> arg1 -> arg2 -> ...
            Edge(expression, expression.Reference, "new");
            Visit(expression.Reference); 
            
            // Constructor arguments evaluated left-to-right
            SyntaxNode? prev = expression.Reference;
            foreach (var arg in expression.Arguments) 
            {
                if (prev != null)
                {
                    Edge(prev, arg, "arg");
                }
                Visit(arg);
                prev = arg;
            }
        }
        protected override void VisitClass(ClassDeclaration classDeclaration) 
        { 
            Id(classDeclaration); 
            foreach (var m in classDeclaration.Methods) 
            {
                Visit(m); 
            }
        }
        
        protected override void VisitConstructor(ConstructorDeclaration constructorDeclaration) 
        { 
            Id(constructorDeclaration); 
            if (constructorDeclaration.Body != null) 
            { 
                Edge(constructorDeclaration, constructorDeclaration.Body); 
                Visit(constructorDeclaration.Body);
            } 
        }
        
        protected override void VisitArrayAccess(ArrayAccessExpression expression) 
        { 
            Id(expression); 
            
            // Model evaluation order: array_access -> reference -> index1 -> index2 -> ...
            Edge(expression, expression.Reference, "array");
            Visit(expression.Reference); 
            
            // Indices evaluated left-to-right
            SyntaxNode? prev = expression.Reference;
            foreach (var arg in expression.Arguments) 
            {
                if (prev != null)
                {
                    Edge(prev, arg, "index");
                }
                Visit(arg);
                prev = arg;
            }
        }
        
        protected override void VisitField(FieldDeclaration fieldDeclaration) 
        { 
            Id(fieldDeclaration); 
            if (fieldDeclaration.DefaultValue != null) 
            {
                Edge(fieldDeclaration, fieldDeclaration.DefaultValue);
                Visit(fieldDeclaration.DefaultValue); 
            }
        }
        
        protected override void VisitParameter(ParameterDeclaration parameterDeclaration) 
        { 
            Id(parameterDeclaration); 
        }
        
        protected override void VisitProperty(PropertyDeclaration propertyDeclaration) 
        { 
            Id(propertyDeclaration); 
        }
        
        protected override void VisitUnary(UnaryExpression expression) 
        { 
            Id(expression); 
            if (expression.Argument != null)
            {
                Edge(expression, expression.Argument);
                Visit(expression.Argument); 
            }
        }

        // Simple wrapper to represent synthetic entry/exit nodes with a SyntaxNode-like shape
        private sealed class SyntheticNode : SyntaxNode
        {
            public string Label { get; }
            public SyntaxNode Owner { get; }
            public override SyntaxCatagory Catagory => SyntaxCatagory.Statement;
            public override SyntaxKind Kind => SyntaxKind.EmptyStatement; // use existing kind for rendering
            public SyntheticNode(SourceSpan span, SyntaxNode owner, string label) : base(span)
            {
                Owner = owner;
                Label = label;
            }
        }
    }
}
