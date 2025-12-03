using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GlassScript.Language.Syntax;

namespace GlassScript.Language.Analysis
{
    /// <summary>
    /// Generates Datalog facts representing the static structure of the AST.
    /// This is different from the CFG facts - it captures the hierarchical structure
    /// of declarations, statements, and expressions.
    /// 
    /// Uses structured IDs for separate compilation support:
    /// Example output for "class C { func f(int i) { return 42; } }":
    ///   class("C", "Global", "C").
    ///   func("C.f.0", "C", "f").
    ///   param("C.f.1", "C.f.0", "i", "int").
    ///   intLiteral("C.f.2", "C.f.0", 42).
    /// </summary>
    public sealed class StructuralDatalogGenerator : SourceVisitor
    {
        private readonly StringBuilder _facts = new StringBuilder();
        private readonly Dictionary<SyntaxNode, string> _ids = new Dictionary<SyntaxNode, string>();
        private readonly Stack<string> _parentStack = new Stack<string>();
        
        // Context for generating structured IDs
        private string _currentClass = "Global";
        private string _currentMethod = "";
        private int _localCounter = 0;
        private int _lambdaCounter = 0;

        public string Generate(SourceDocument doc)
        {
            _facts.Clear();
            _ids.Clear();
            _parentStack.Clear();
            _currentClass = "Global";
            _currentMethod = "";
            _localCounter = 0;
            _lambdaCounter = 0;

            _facts.AppendLine("// ========================================");
            _facts.AppendLine("// Structural Datalog Facts");
            _facts.AppendLine("// Represents the static AST structure");
            _facts.AppendLine("// Uses structured IDs for separate compilation");
            _facts.AppendLine("// ========================================");
            _facts.AppendLine();
            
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
            return id;
        }

        private string CurrentParent => _parentStack.Count > 0 ? _parentStack.Peek() : "null";

        private void Append(string fact) => _facts.AppendLine(fact);

        private void WithParent(SyntaxNode node, Action action)
        {
            var id = Id(node);
            _parentStack.Push(id);
            try
            {
                action();
            }
            finally
            {
                _parentStack.Pop();
            }
        }

        // Declarations

        protected override void VisitClass(ClassDeclaration classDeclaration)
        {
            // Enter class context
            var prevClass = _currentClass;
            _currentClass = classDeclaration.Name;
            
            var id = Id(classDeclaration);
            var parent = CurrentParent;
            Append($"class(\"{id}\", \"{parent}\", \"{classDeclaration.Name}\").");
            
            WithParent(classDeclaration, () =>
            {
                foreach (var field in classDeclaration.Fields) Visit(field);
                foreach (var ctor in classDeclaration.Constructors) Visit(ctor);
                foreach (var prop in classDeclaration.Properties) Visit(prop);
                foreach (var method in classDeclaration.Methods) Visit(method);
            });
            
            // Restore context
            _currentClass = prevClass;
        }

        protected override void VisitMethod(MethodDeclaration methodDeclaration)
        {
            // Enter method context
            var prevMethod = _currentMethod;
            var prevCounter = _localCounter;
            var prevLambdaCounter = _lambdaCounter;
            
            _currentMethod = methodDeclaration.Name;
            _localCounter = 0;
            _lambdaCounter = 0;
            
            var id = Id(methodDeclaration);
            var parent = CurrentParent;
            var returnType = methodDeclaration.ReturnType ?? "void";
            Append($"func(\"{id}\", \"{parent}\", \"{methodDeclaration.Name}\", \"{returnType}\").");
            
            WithParent(methodDeclaration, () =>
            {
                foreach (var param in methodDeclaration.Parameters) Visit(param);
                if (methodDeclaration.Body != null) Visit(methodDeclaration.Body);
            });
            
            // Restore context
            _currentMethod = prevMethod;
            _localCounter = prevCounter;
            _lambdaCounter = prevLambdaCounter;
        }

        protected override void VisitConstructor(ConstructorDeclaration constructorDeclaration)
        {
            // Enter constructor context
            var prevMethod = _currentMethod;
            var prevCounter = _localCounter;
            var prevLambdaCounter = _lambdaCounter;
            
            _currentMethod = constructorDeclaration.Name;
            _localCounter = 0;
            _lambdaCounter = 0;
            
            var id = Id(constructorDeclaration);
            var parent = CurrentParent;
            Append($"constructor(\"{id}\", \"{parent}\", \"{constructorDeclaration.Name}\").");
            
            WithParent(constructorDeclaration, () =>
            {
                foreach (var param in constructorDeclaration.Parameters) Visit(param);
                if (constructorDeclaration.Body != null) Visit(constructorDeclaration.Body);
            });
            
            // Restore context
            _currentMethod = prevMethod;
            _localCounter = prevCounter;
            _lambdaCounter = prevLambdaCounter;
        }

        protected override void VisitField(FieldDeclaration fieldDeclaration)
        {
            var id = Id(fieldDeclaration);
            var parent = CurrentParent;
            Append($"field(\"{id}\", \"{parent}\", \"{fieldDeclaration.Name}\", \"{fieldDeclaration.Type}\").");
            
            if (fieldDeclaration.DefaultValue != null)
            {
                WithParent(fieldDeclaration, () => Visit(fieldDeclaration.DefaultValue));
            }
        }

        protected override void VisitProperty(PropertyDeclaration propertyDeclaration)
        {
            var id = Id(propertyDeclaration);
            var parent = CurrentParent;
            Append($"property(\"{id}\", \"{parent}\", \"{propertyDeclaration.Name}\", \"{propertyDeclaration.Type}\").");
            
            WithParent(propertyDeclaration, () =>
            {
                if (propertyDeclaration.GetMethod != null)
                {
                    var gid = Id(propertyDeclaration.GetMethod);
                    Append($"getter(\"{gid}\", \"{id}\").");
                    Visit(propertyDeclaration.GetMethod);
                }
                if (propertyDeclaration.SetMethod != null)
                {
                    var sid = Id(propertyDeclaration.SetMethod);
                    Append($"setter(\"{sid}\", \"{id}\").");
                    Visit(propertyDeclaration.SetMethod);
                }
            });
        }

        protected override void VisitParameter(ParameterDeclaration parameterDeclaration)
        {
            var id = Id(parameterDeclaration);
            var parent = CurrentParent;
            Append($"param(\"{id}\", \"{parent}\", \"{parameterDeclaration.Name}\", \"{parameterDeclaration.Type}\").");
        }

        protected override void VisitVariable(VariableDeclaration variableDeclaration)
        {
            var id = Id(variableDeclaration);
            var parent = CurrentParent;
            var type = variableDeclaration.Type ?? "var";
            Append($"varDecl(\"{id}\", \"{parent}\", \"{variableDeclaration.Name}\", \"{type}\").");
            
            if (variableDeclaration.Value != null)
            {
                WithParent(variableDeclaration, () => Visit(variableDeclaration.Value));
            }
        }

        // Statements

        protected override void VisitBlock(BlockStatement statement)
        {
            var id = Id(statement);
            var parent = CurrentParent;
            Append($"block(\"{id}\", \"{parent}\").");
            
            WithParent(statement, () =>
            {
                foreach (var child in statement.Contents)
                {
                    Visit(child);
                }
            });
        }

        protected override void VisitIf(IfStatement statement)
        {
            var id = Id(statement);
            var parent = CurrentParent;
            Append($"ifStmt(\"{id}\", \"{parent}\").");
            
            WithParent(statement, () =>
            {
                if (statement.Predicate != null)
                {
                    var predId = Id(statement.Predicate);
                    Append($"ifPredicate(\"{predId}\", \"{id}\").");
                    Visit(statement.Predicate);
                }
                if (statement.Body != null)
                {
                    var thenId = Id(statement.Body);
                    Append($"thenBranch(\"{thenId}\", \"{id}\").");
                    Visit(statement.Body);
                }
                if (statement.ElseStatement != null)
                {
                    Visit(statement.ElseStatement);
                }
            });
        }

        protected override void VisitElse(ElseStatement statement)
        {
            var id = Id(statement);
            var parent = CurrentParent;
            Append($"elseStmt(\"{id}\", \"{parent}\").");
            
            if (statement.Body != null)
            {
                WithParent(statement, () =>
                {
                    var elseId = Id(statement.Body);
                    Append($"elseBranch(\"{elseId}\", \"{id}\").");
                    Visit(statement.Body);
                });
            }
        }

        protected override void VisitWhile(WhileStatement statement)
        {
            var id = Id(statement);
            var parent = CurrentParent;
            var kind = statement.IsDoWhile ? "doWhileStmt" : "whileStmt";
            Append($"{kind}(\"{id}\", \"{parent}\").");
            
            WithParent(statement, () =>
            {
                if (statement.Predicate != null)
                {
                    var predId = Id(statement.Predicate);
                    Append($"whilePredicate(\"{predId}\", \"{id}\").");
                    Visit(statement.Predicate);
                }
                if (statement.Body != null)
                {
                    var bodyId = Id(statement.Body);
                    Append($"whileBody(\"{bodyId}\", \"{id}\").");
                    Visit(statement.Body);
                }
            });
        }

        protected override void VisitFor(ForStatement statement)
        {
            var id = Id(statement);
            var parent = CurrentParent;
            Append($"forStmt(\"{id}\", \"{parent}\").");
            
            WithParent(statement, () =>
            {
                if (statement.Initialization != null)
                {
                    var initId = Id(statement.Initialization);
                    Append($"forInit(\"{initId}\", \"{id}\").");
                    Visit(statement.Initialization);
                }
                if (statement.Condition != null)
                {
                    var condId = Id(statement.Condition);
                    Append($"forCondition(\"{condId}\", \"{id}\").");
                    Visit(statement.Condition);
                }
                if (statement.Increment != null)
                {
                    var incId = Id(statement.Increment);
                    Append($"forIncrement(\"{incId}\", \"{id}\").");
                    Visit(statement.Increment);
                }
                if (statement.Body != null)
                {
                    var bodyId = Id(statement.Body);
                    Append($"forBody(\"{bodyId}\", \"{id}\").");
                    Visit(statement.Body);
                }
            });
        }

        protected override void VisitSwitch(SwitchStatement statement)
        {
            var id = Id(statement);
            var parent = CurrentParent;
            Append($"switchStmt(\"{id}\", \"{parent}\").");
            
            WithParent(statement, () =>
            {
                foreach (var caseStmt in statement.Cases)
                {
                    Visit(caseStmt);
                }
            });
        }

        protected override void VisitCase(CaseStatement statement)
        {
            var id = Id(statement);
            var parent = CurrentParent;
            Append($"caseStmt(\"{id}\", \"{parent}\").");
            
            WithParent(statement, () =>
            {
                foreach (var condition in statement.Cases)
                {
                    var condId = Id(condition);
                    Append($"caseCondition(\"{condId}\", \"{id}\").");
                    Visit(condition);
                }
                foreach (var bodyStmt in statement.Body)
                {
                    Visit(bodyStmt);
                }
            });
        }

        protected override void VisitBreak(BreakStatement statement)
        {
            var id = Id(statement);
            var parent = CurrentParent;
            Append($"breakStmt(\"{id}\", \"{parent}\").");
        }

        protected override void VisitContinue(ContinueStatement statement)
        {
            var id = Id(statement);
            var parent = CurrentParent;
            Append($"continueStmt(\"{id}\", \"{parent}\").");
        }

        protected override void VisitEmpty(EmptyStatement statement)
        {
            var id = Id(statement);
            var parent = CurrentParent;
            Append($"emptyStmt(\"{id}\", \"{parent}\").");
        }

        // Expressions

        protected override void VisitIdentifier(IdentifierExpression expression)
        {
            var id = Id(expression);
            var parent = CurrentParent;
            Append($"identifier(\"{id}\", \"{parent}\", \"{expression.Identifier}\").");
        }

        protected override void VisitConstant(ConstantExpression expression)
        {
            var id = Id(expression);
            var parent = CurrentParent;
            
            switch (expression.ConstentKind)
            {
                case ConstantKind.Integer:
                    Append($"intLiteral(\"{id}\", \"{parent}\", {expression.Value}).");
                    break;
                case ConstantKind.Float:
                    Append($"floatLiteral(\"{id}\", \"{parent}\", {expression.Value}).");
                    break;
                case ConstantKind.String:
                    var escaped = expression.Value.Replace("\\", "\\\\").Replace("\"", "\\\"");
                    Append($"stringLiteral(\"{id}\", \"{parent}\", \"{escaped}\").");
                    break;
                case ConstantKind.Boolean:
                    Append($"boolLiteral(\"{id}\", \"{parent}\", {expression.Value}).");
                    break;
            }
        }

        protected override void VisitAssignment(BinaryExpression expression)
        {
            var id = Id(expression);
            var parent = CurrentParent;
            Append($"assignment(\"{id}\", \"{parent}\", \"{expression.Operator}\").");
            
            WithParent(expression, () =>
            {
                if (expression.Left != null)
                {
                    var leftId = Id(expression.Left);
                    Append($"assignTarget(\"{leftId}\", \"{id}\").");
                    Visit(expression.Left);
                }
                if (expression.Right != null)
                {
                    var rightId = Id(expression.Right);
                    Append($"assignValue(\"{rightId}\", \"{id}\").");
                    Visit(expression.Right);
                }
            });
        }

        protected override void VisitArithmetic(BinaryExpression expression)
        {
            var id = Id(expression);
            var parent = CurrentParent;
            Append($"arithmetic(\"{id}\", \"{parent}\", \"{expression.Operator}\").");
            
            WithParent(expression, () =>
            {
                if (expression.Left != null)
                {
                    var leftId = Id(expression.Left);
                    Append($"leftOperand(\"{leftId}\", \"{id}\").");
                    Visit(expression.Left);
                }
                if (expression.Right != null)
                {
                    var rightId = Id(expression.Right);
                    Append($"rightOperand(\"{rightId}\", \"{id}\").");
                    Visit(expression.Right);
                }
            });
        }

        protected override void VisitLogical(BinaryExpression expression)
        {
            var id = Id(expression);
            var parent = CurrentParent;
            Append($"logical(\"{id}\", \"{parent}\", \"{expression.Operator}\").");
            
            WithParent(expression, () =>
            {
                if (expression.Left != null)
                {
                    var leftId = Id(expression.Left);
                    Append($"leftOperand(\"{leftId}\", \"{id}\").");
                    Visit(expression.Left);
                }
                if (expression.Right != null)
                {
                    var rightId = Id(expression.Right);
                    Append($"rightOperand(\"{rightId}\", \"{id}\").");
                    Visit(expression.Right);
                }
            });
        }

        protected override void VisitBitwise(BinaryExpression expression)
        {
            var id = Id(expression);
            var parent = CurrentParent;
            Append($"bitwise(\"{id}\", \"{parent}\", \"{expression.Operator}\").");
            
            WithParent(expression, () =>
            {
                if (expression.Left != null)
                {
                    var leftId = Id(expression.Left);
                    Append($"leftOperand(\"{leftId}\", \"{id}\").");
                    Visit(expression.Left);
                }
                if (expression.Right != null)
                {
                    var rightId = Id(expression.Right);
                    Append($"rightOperand(\"{rightId}\", \"{id}\").");
                    Visit(expression.Right);
                }
            });
        }

        protected override void VisitUnary(UnaryExpression expression)
        {
            var id = Id(expression);
            var parent = CurrentParent;
            Append($"unary(\"{id}\", \"{parent}\", \"{expression.Operator}\").");
            
            if (expression.Argument != null)
            {
                WithParent(expression, () =>
                {
                    var argId = Id(expression.Argument);
                    Append($"unaryOperand(\"{argId}\", \"{id}\").");
                    Visit(expression.Argument);
                });
            }
        }

        protected override void VisitMethodCall(MethodCallExpression expression)
        {
            var id = Id(expression);
            var parent = CurrentParent;
            Append($"methodCall(\"{id}\", \"{parent}\").");
            
            WithParent(expression, () =>
            {
                if (expression.Reference != null)
                {
                    var refId = Id(expression.Reference);
                    Append($"callTarget(\"{refId}\", \"{id}\").");
                    Visit(expression.Reference);
                }
                
                int argIndex = 0;
                foreach (var arg in expression.Arguments)
                {
                    var argId = Id(arg);
                    Append($"callArgument(\"{argId}\", \"{id}\", {argIndex}).");
                    Visit(arg);
                    argIndex++;
                }
            });
        }

        protected override void VisitNew(NewExpression expression)
        {
            var id = Id(expression);
            var parent = CurrentParent;
            Append($"newExpression(\"{id}\", \"{parent}\").");
            
            WithParent(expression, () =>
            {
                if (expression.Reference != null)
                {
                    var refId = Id(expression.Reference);
                    Append($"newType(\"{refId}\", \"{id}\").");
                    Visit(expression.Reference);
                }
                
                int argIndex = 0;
                foreach (var arg in expression.Arguments)
                {
                    var argId = Id(arg);
                    Append($"newArgument(\"{argId}\", \"{id}\", {argIndex}).");
                    Visit(arg);
                    argIndex++;
                }
            });
        }

        protected override void VisitArrayAccess(ArrayAccessExpression expression)
        {
            var id = Id(expression);
            var parent = CurrentParent;
            Append($"arrayAccess(\"{id}\", \"{parent}\").");
            
            WithParent(expression, () =>
            {
                if (expression.Reference != null)
                {
                    var refId = Id(expression.Reference);
                    Append($"arrayTarget(\"{refId}\", \"{id}\").");
                    Visit(expression.Reference);
                }
                
                int indexNum = 0;
                foreach (var index in expression.Arguments)
                {
                    var indexId = Id(index);
                    Append($"arrayIndex(\"{indexId}\", \"{id}\", {indexNum}).");
                    Visit(index);
                    indexNum++;
                }
            });
        }

        protected override void VisitReference(ReferenceExpression expression)
        {
            var id = Id(expression);
            var parent = CurrentParent;
            Append($"reference(\"{id}\", \"{parent}\").");
            
            WithParent(expression, () =>
            {
                int partIndex = 0;
                foreach (var part in expression.References)
                {
                    var partId = Id(part);
                    Append($"refPart(\"{partId}\", \"{id}\", {partIndex}).");
                    Visit(part);
                    partIndex++;
                }
            });
        }

        protected override void VisitLambda(LambdaExpression expression)
        {
            // Lambda gets its own nested context
            var prevMethod = _currentMethod;
            var prevCounter = _localCounter;
            
            var id = Id(expression);
            var parent = CurrentParent;
            Append($"lambda(\"{id}\", \"{parent}\").");
            
            _currentMethod = id;  // Use the lambda ID as the method context
            _localCounter = 0;
            
            WithParent(expression, () =>
            {
                foreach (var param in expression.Parameters)
                {
                    Visit(param);
                }
                if (expression.Body != null)
                {
                    var bodyId = Id(expression.Body);
                    Append($"lambdaBody(\"{bodyId}\", \"{id}\").");
                    Visit(expression.Body);
                }
            });
            
            // Restore context
            _currentMethod = prevMethod;
            _localCounter = prevCounter;
        }
    }
}
