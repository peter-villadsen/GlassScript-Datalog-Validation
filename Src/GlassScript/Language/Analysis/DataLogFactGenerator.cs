using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GlassScript.Language.Syntax;

namespace GlassScript.Language.Analysis
{
    // Generates Souffl� Datalog facts for control-flow graphs and reaching definitions.
    // Facts use structured IDs for separate compilation support:
    //   node(Id, Kind, StartLine, StartCol, EndLine, EndCol) where Id = "ClassName.MethodName.LocalNum"
    //   edge(FromId, ToId).
    //   def(Var, Id).
    //   use(Var, Id).
    //   param(Var, Id).
    //   ret(Id).
    //   function(Id, ClassName, MethodName).  // function/method/constructor declaration
    //   call(CallSiteId, TargetMethodName).   // method call site
    // IDs are stable across separate compilations.
    public sealed class DataLogFactGenerator : SourceVisitor
    {
        private readonly StringBuilder _facts = new StringBuilder();
        private readonly Dictionary<SyntaxNode, string> _ids = new Dictionary<SyntaxNode, string>();

        // Maintain a simple stack of the last node in the current sequence to connect edges.
        private readonly Stack<string> _sequenceTail = new Stack<string>();
        
        // Context for generating structured IDs
        private string _currentClass = "Global";
        private string _currentMethod = "";
        private string _currentFunctionId = "";  // Track current function ID for containment
        private int _localCounter = 0;
        
        // Track lambda counter for synthetic names
        private int _lambdaCounter = 0;

        public string Generate(SourceDocument doc)
        {
            _facts.Clear();
            _ids.Clear();
            _sequenceTail.Clear();
            _currentClass = "Global";
            _currentMethod = "";
            _localCounter = 0;
            _lambdaCounter = 0;

            Visit(doc);
            return _facts.ToString();
        }

        private string Id(SyntaxNode node)
        {
            if (node == null) return "null";
            if (_ids.TryGetValue(node, out var id)) return id;
            
            // Generate structured ID based on context
            if (node is ClassDeclaration cls)
            {
                id = cls.Name;
            }
            else if (node is MethodDeclaration method)
            {
                id = $"{_currentClass}.{method.Name}.0";
            }
            else if (node is ConstructorDeclaration ctor)
            {
                id = $"{_currentClass}.{ctor.Name}.0";
            }
            else if (node is LambdaExpression)
            {
                _lambdaCounter++;
                id = $"{_currentClass}.{_currentMethod}.lambda${_lambdaCounter}.0";
            }
            else
            {
                // Regular node within current method context
                _localCounter++;
                id = $"{_currentClass}.{_currentMethod}.{_localCounter}";
            }
            
            _ids[node] = id;
            var s = node.Span.Start; var e = node.Span.End;
            Append($"node(\"{id}\", \"{node.Kind}\", {s.Line}, {s.Column}, {e.Line}, {e.Column}).\n");
            
            // Emit containment fact for non-function nodes
            if (!string.IsNullOrEmpty(_currentFunctionId) && 
                !(node is MethodDeclaration) && 
                !(node is ConstructorDeclaration))
            {
                Append($"funcContains(\"{_currentFunctionId}\", \"{id}\").\n");
            }
            
            return id;
        }

        private void Append(string text) => _facts.Append(text);

        private void Edge(SyntaxNode from, SyntaxNode to)
        {
            if (from == null || to == null) return;
            Append($"edge(\"{Id(from)}\", \"{Id(to)}\").\n");
        }

        private void SeqConnect(SyntaxNode next)
        {
            var nextId = Id(next);
            if (_sequenceTail.Count > 0)
            {
                var tail = _sequenceTail.Pop();
                Append($"edge(\"{tail}\", \"{nextId}\").\n");
            }
            _sequenceTail.Push(nextId);
        }
        
        // Helper to extract method name from a call reference
        private string ExtractMethodName(Expression reference)
        {
            if (reference is IdentifierExpression id)
            {
                return id.Identifier;
            }
            else if (reference is ReferenceExpression refExpr)
            {
                // For obj.method() calls, extract the method name (last part)
                var lastPart = refExpr.References.LastOrDefault();
                if (lastPart is IdentifierExpression lastId)
                {
                    return lastId.Identifier;
                }
            }
            return "";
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
                    Append($"ret(\"{Id(ret)}\").\n");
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
            Append($"def(\"{variableDeclaration.Name}\", \"{id}\").\n");
            if (variableDeclaration.Value != null)
            {
                Edge(variableDeclaration, variableDeclaration.Value);
                Visit(variableDeclaration.Value);
            }
        }

        protected override void VisitIdentifier(IdentifierExpression expression)
        {
            Append($"use(\"{expression.Identifier}\", \"{Id(expression)}\").\n");
        }

        protected override void VisitIf(IfStatement statement)
        {
            var ifId = Id(statement);
            var predId = Id(statement.Predicate);
            
            // Track if condition for branch analysis
            Append($"ifCondition(\"{ifId}\", \"{predId}\").\n");
            
            // Track which block is then vs else
            if (statement.Body != null)
            {
                Append($"thenBranch(\"{ifId}\", \"{Id(statement.Body)}\").\n");
            }
            if (statement.ElseStatement?.Body != null)
            {
                Append($"elseBranch(\"{ifId}\", \"{Id(statement.ElseStatement.Body)}\").\n");
            }
            
            // Track comparison in condition if it's a binary expression
            if (statement.Predicate is BinaryExpression binExpr && 
                (binExpr.Operator == BinaryOperator.Equal ||
                 binExpr.Operator == BinaryOperator.NotEqual ||
                 binExpr.Operator == BinaryOperator.LessThan ||
                 binExpr.Operator == BinaryOperator.GreaterThan ||
                 binExpr.Operator == BinaryOperator.LessThanOrEqual ||
                 binExpr.Operator == BinaryOperator.GreaterThanOrEqual))
            {
                TrackComparison(binExpr);
            }
            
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
            var predId = Id(statement.Predicate);
            
            // Track while condition for constant folding and dead loop detection
            Append($"loopCondition(\"{wId}\", \"{predId}\").\n");
            
            // Track comparison in condition if it's a binary expression
            if (statement.Predicate is BinaryExpression binExpr && 
                (binExpr.Operator == BinaryOperator.Equal ||
                 binExpr.Operator == BinaryOperator.NotEqual ||
                 binExpr.Operator == BinaryOperator.LessThan ||
                 binExpr.Operator == BinaryOperator.GreaterThan ||
                 binExpr.Operator == BinaryOperator.LessThanOrEqual ||
                 binExpr.Operator == BinaryOperator.GreaterThanOrEqual))
            {
                TrackComparison(binExpr);
            }
            
            // condition
            Edge(statement, statement.Predicate);
            Visit(statement.Predicate);
            // while -> body
            if (statement.Body != null)
            {
                Edge(statement, statement.Body);
                Visit(statement.Body);
                // loop back edge body -> while
                Append($"edge(\"{Id(statement.Body)}\", \"{wId}\").\n");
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
                var condId = Id(statement.Condition);
                
                // Track for-loop condition for constant folding
                Append($"loopCondition(\"{fId}\", \"{condId}\").\n");
                
                // Track comparison in condition if it's a binary expression
                if (statement.Condition is BinaryExpression binExpr && 
                    (binExpr.Operator == BinaryOperator.Equal ||
                     binExpr.Operator == BinaryOperator.NotEqual ||
                     binExpr.Operator == BinaryOperator.LessThan ||
                     binExpr.Operator == BinaryOperator.GreaterThan ||
                     binExpr.Operator == BinaryOperator.LessThanOrEqual ||
                     binExpr.Operator == BinaryOperator.GreaterThanOrEqual))
                {
                    TrackComparison(binExpr);
                }
                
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
            // Enter method context
            var prevMethod = _currentMethod;
            var prevCounter = _localCounter;
            var prevLambdaCounter = _lambdaCounter;
            var prevFunctionId = _currentFunctionId;
            
            _currentMethod = methodDeclaration.Name;
            _localCounter = 0;
            _lambdaCounter = 0;
            
            var mid = Id(methodDeclaration);
            _currentFunctionId = mid;  // Track current function for containment
            
            // Emit function fact
            Append($"function(\"{mid}\", \"{_currentClass}\", \"{methodDeclaration.Name}\").\n");
            
            foreach (var p in methodDeclaration.Parameters)
            {
                Append($"param(\"{p.Name}\", \"{mid}\").\n");
            }
            if (methodDeclaration.Body != null)
            {
                Edge(methodDeclaration, methodDeclaration.Body);
                Visit(methodDeclaration.Body);
            }
            
            // Restore context
            _currentMethod = prevMethod;
            _localCounter = prevCounter;
            _lambdaCounter = prevLambdaCounter;
            _currentFunctionId = prevFunctionId;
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
                    Append($"def(\"{lid.Identifier}\", \"{assignId}\").\n");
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
        
        // Track comparison operations for value analysis
        protected void TrackComparison(BinaryExpression expression)
        {
            var exprId = Id(expression);
            var op = expression.Operator;
            
            // Track all comparisons as binary ops for constant folding
            var leftId = Id(expression.Left);
            var rightId = expression.Right != null ? Id(expression.Right) : "null";
            Append($"binaryOp(\"{exprId}\", \"{op}\", \"{leftId}\", \"{rightId}\").\n");
            
            // Track comparisons with constants (e.g., a > 0, ptr == null)
            if (expression.Left is IdentifierExpression leftVar && expression.Right is ConstantExpression rightConst)
            {
                var varName = leftVar.Identifier;
                var constId = Id(rightConst);
                
                // Format: comparison(exprId, var, operator, constantNode)
                Append($"comparison(\"{exprId}\", \"{varName}\", \"{op}\", \"{constId}\").\n");
            }
            else if (expression.Left is ConstantExpression leftConst && expression.Right is IdentifierExpression rightVar)
            {
                var varName = rightVar.Identifier;
                var constId = Id(leftConst);
                
                // Flip operator for reversed comparison (0 < a becomes a > 0)
                var flippedOp = FlipComparisonOperator(op);
                Append($"comparison(\"{exprId}\", \"{varName}\", \"{flippedOp}\", \"{constId}\").\n");
            }
        }
        
        private BinaryOperator FlipComparisonOperator(BinaryOperator op)
        {
            return op switch
            {
                BinaryOperator.LessThan => BinaryOperator.GreaterThan,
                BinaryOperator.GreaterThan => BinaryOperator.LessThan,
                BinaryOperator.LessThanOrEqual => BinaryOperator.GreaterThanOrEqual,
                BinaryOperator.GreaterThanOrEqual => BinaryOperator.LessThanOrEqual,
                _ => op // Equal, NotEqual don't need flipping
            };
        }

        protected override void VisitConstant(ConstantExpression expression)
        {
            var id = Id(expression);
            
            // Track constant values for analysis
            if (expression.Value != null)
            {
                var value = expression.Value.ToString() ?? "";
                Append($"constantValue(\"{id}\", \"{value}\").\n");
                
                // Special tracking for zero (division safety)
                if (value == "0")
                {
                    Append($"constantZero(\"{id}\").\n");
                }
                
                // Special tracking for null (dereference safety)
                if (value.ToLower() == "null")
                {
                    Append($"constantNull(\"{id}\").\n");
                }
            }
        }

        protected override void VisitLambda(LambdaExpression expression)
        {
            // Lambda gets its own nested context
            var prevMethod = _currentMethod;
            var prevCounter = _localCounter;
            
            var id = Id(expression);
            _currentMethod = id;  // Use the lambda ID as the method context
            _localCounter = 0;
            
            foreach (var p in expression.Parameters)
            {
                Append($"param(\"{p.Name}\", \"{id}\").\n");
            }
            if (expression.Body != null)
            {
                Visit(expression.Body);
            }
            
            // Restore context
            _currentMethod = prevMethod;
            _localCounter = prevCounter;
        }

        protected override void VisitMethodCall(MethodCallExpression expression)
        {
            var id = Id(expression);
            
            // Extract target method name and emit call fact
            string targetName = ExtractMethodName(expression.Reference);
            if (!string.IsNullOrEmpty(targetName))
            {
                Append($"call(\"{id}\", \"{targetName}\").\n");
            }
            
            // Track dereference for null pointer analysis (obj.method() calls)
            if (expression.Reference is ReferenceExpression refExpr)
            {
                var firstRef = refExpr.References.FirstOrDefault();
                if (firstRef is IdentifierExpression baseId)
                {
                    Append($"dereference(\"{id}\", \"{baseId.Identifier}\").\n");
                }
            }
            
            // Model evaluation order: method_call -> reference -> arg1 -> arg2 -> ... -> argN
            Edge(expression, expression.Reference);
            Visit(expression.Reference);
            
            // Arguments evaluated left-to-right
            SyntaxNode prev = expression.Reference;
            foreach (var arg in expression.Arguments)
            {
                Edge(prev, arg);
                Visit(arg);
                prev = arg;
            }
        }

        protected override void VisitReference(ReferenceExpression expression)
        {
            var id = Id(expression);
            
            // Track dereference for null pointer analysis  
            // If we have obj.field or obj.method, we're dereferencing obj
            var firstRef = expression.References.FirstOrDefault();
            if (firstRef is IdentifierExpression baseId)
            {
                Append($"dereference(\"{id}\", \"{baseId.Identifier}\").\n");
            }
            
            foreach (var part in expression.References)
            {
                Visit(part);
            }
        }

        protected override void VisitNew(NewExpression expression)
        {
            var id = Id(expression);
            
            // Model evaluation order: new -> type_reference -> arg1 -> arg2 -> ...
            Edge(expression, expression.Reference);
            Visit(expression.Reference);
            
            // Constructor arguments evaluated left-to-right
            SyntaxNode prev = expression.Reference;
            foreach (var a in expression.Arguments)
            {
                Edge(prev, a);
                Visit(a);
                prev = a;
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
            var exprId = Id(expression);
            
            // Track division operations for divide-by-zero analysis
            if (expression.Operator == BinaryOperator.Div || expression.Operator == BinaryOperator.Mod)
            {
                var leftId = Id(expression.Left);
                var rightId = expression.Right != null ? Id(expression.Right) : "null";
                Append($"division(\"{exprId}\", \"{leftId}\", \"{rightId}\").\n");
            }
            
            // Track all arithmetic operations for constant folding
            var leftId2 = Id(expression.Left);
            var rightId2 = expression.Right != null ? Id(expression.Right) : "null";
            Append($"binaryOp(\"{exprId}\", \"{expression.Operator}\", \"{leftId2}\", \"{rightId2}\").\n");
            
            // Model left-to-right evaluation: expression -> left -> right
            Edge(expression, expression.Left);
            Visit(expression.Left);
            
            if (expression.Right != null)
            {
                Edge(expression.Left, expression.Right);
                Visit(expression.Right);
            }
        }

        protected override void VisitArrayAccess(ArrayAccessExpression expression)
        {
            var id = Id(expression);
            
            // Model evaluation order: array_access -> reference -> index1 -> index2 -> ...
            Edge(expression, expression.Reference);
            Visit(expression.Reference);
            
            // Indices evaluated left-to-right
            SyntaxNode prev = expression.Reference;
            foreach (var arg in expression.Arguments)
            {
                Edge(prev, arg);
                Visit(arg);
                prev = arg;
            }
        }

        protected override void VisitBitwise(BinaryExpression expression)
        {
            var exprId = Id(expression);
            
            // Track bitwise operations for constant folding
            var leftId = Id(expression.Left);
            var rightId = expression.Right != null ? Id(expression.Right) : "null";
            Append($"binaryOp(\"{exprId}\", \"{expression.Operator}\", \"{leftId}\", \"{rightId}\").\n");
            
            // Model left-to-right evaluation: expression -> left -> right
            Edge(expression, expression.Left);
            Visit(expression.Left);
            
            if (expression.Right != null)
            {
                Edge(expression.Left, expression.Right);
                Visit(expression.Right);
            }
        }

        protected override void VisitClass(ClassDeclaration classDeclaration)
        {
            // Enter class context
            var prevClass = _currentClass;
            _currentClass = classDeclaration.Name;
            
            Id(classDeclaration);
            foreach (var f in classDeclaration.Fields) Visit(f);
            foreach (var c in classDeclaration.Constructors) Visit(c);
            foreach (var p in classDeclaration.Properties) Visit(p);
            foreach (var m in classDeclaration.Methods) Visit(m);
            
            // Restore context
            _currentClass = prevClass;
        }

        protected override void VisitConstructor(ConstructorDeclaration constructorDeclaration)
        {
            // Enter constructor context
            var prevMethod = _currentMethod;
            var prevCounter = _localCounter;
            var prevLambdaCounter = _lambdaCounter;
            var prevFunctionId = _currentFunctionId;
            
            _currentMethod = constructorDeclaration.Name;
            _localCounter = 0;
            _lambdaCounter = 0;
            
            var cid = Id(constructorDeclaration);
            _currentFunctionId = cid;  // Track current function for containment
            
            // Emit function fact for constructor
            Append($"function(\"{cid}\", \"{_currentClass}\", \"{constructorDeclaration.Name}\").\n");
            
            foreach (var p in constructorDeclaration.Parameters)
            {
                Append($"param(\"{p.Name}\", \"{cid}\").\n");
            }
            if (constructorDeclaration.Body != null)
            {
                Edge(constructorDeclaration, constructorDeclaration.Body);
                Visit(constructorDeclaration.Body);
            }
            
            // Restore context
            _currentMethod = prevMethod;
            _localCounter = prevCounter;
            _lambdaCounter = prevLambdaCounter;
            _currentFunctionId = prevFunctionId;
        }

        protected override void VisitField(FieldDeclaration fieldDeclaration)
        {
            Id(fieldDeclaration);
            if (fieldDeclaration.DefaultValue != null) Visit(fieldDeclaration.DefaultValue);
        }

        protected override void VisitLogical(BinaryExpression expression)
        {
            var logicalId = Id(expression);
            
            // Track logical operations for constant folding
            var leftId = Id(expression.Left);
            var rightId = expression.Right != null ? Id(expression.Right) : "null";
            Append($"binaryOp(\"{logicalId}\", \"{expression.Operator}\", \"{leftId}\", \"{rightId}\").\n");
            
            // Model short-circuit evaluation:
            // For && (LogicalAnd): evaluate left first
            //   - If left is false, skip right (short-circuit to expression result)
            //   - If left is true, evaluate right
            // For || (LogicalOr): evaluate left first
            //   - If left is true, skip right (short-circuit to expression result)
            //   - If left is false, evaluate right
            
            // Edge: logical expression node -> left operand (always evaluate left first)
            Edge(expression, expression.Left);
            Visit(expression.Left);
            
            // Edge: left operand -> right operand (conditional evaluation)
            // This represents: "if we need to evaluate right based on left's value"
            if (expression.Right != null)
            {
                Edge(expression.Left, expression.Right);
                Visit(expression.Right);
            }
            
            // Note: In a real CFG, we would have:
            // - left -> right (if && and left is true, or || and left is false)
            // - left -> expression_result (if && and left is false, or || and left is true)
            // But without runtime value information, we model the potential path
            // The actual short-circuit behavior would be visible in concrete execution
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
            var id = Id(expression);
            
            // Unary operators evaluate their argument
            if (expression.Argument != null)
            {
                Edge(expression, expression.Argument);
                Visit(expression.Argument);
            }
        }
    }
}
