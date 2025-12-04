using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GlassScript.Language.Syntax
{
    public abstract class SourceVisitor
    {
        public void Visit(SyntaxNode node)
        {
            switch (node)
            {
                case SourceDocument doc:
                    VisitDocument(doc);
                    break;
                case Expression expr:
                    VisitExpression(expr);
                    break;
                case Statement stmt:
                    VisitStatement(stmt);
                    break;
                case Declaration decl:
                    VisitDeclaration(decl);
                    break;
            }
        }

        protected abstract void VisitArithmetic(BinaryExpression expression);

        protected abstract void VisitArrayAccess(ArrayAccessExpression expression);

        protected abstract void VisitAssignment(BinaryExpression expression);

        protected void VisitBinary(BinaryExpression expression)
        {
            switch (expression.Operator)
            {
                case BinaryOperator.Add:
                case BinaryOperator.Div:
                case BinaryOperator.Mod:
                case BinaryOperator.Sub:
                case BinaryOperator.Mul:
                    VisitArithmetic(expression);
                    break;

                case BinaryOperator.Assign:
                case BinaryOperator.AddAssign:
                case BinaryOperator.AndAssign:
                case BinaryOperator.DivAssign:
                case BinaryOperator.ModAssign:
                case BinaryOperator.MulAssign:
                case BinaryOperator.OrAssign:
                case BinaryOperator.SubAssign:
                case BinaryOperator.XorAssign:
                    VisitAssignment(expression);
                    break;

                case BinaryOperator.Equal:
                case BinaryOperator.GreaterThan:
                case BinaryOperator.GreaterThanOrEqual:
                case BinaryOperator.LessThanOrEqual:
                case BinaryOperator.LogicalAnd:
                case BinaryOperator.LogicalOr:
                case BinaryOperator.NotEqual:
                    VisitLogical(expression);
                    break;

                case BinaryOperator.BitwiseAnd:
                case BinaryOperator.BitwiseOr:
                case BinaryOperator.BitwiseXor:
                    VisitBitwise(expression);
                    break;
            }
        }

        protected abstract void VisitBitwise(BinaryExpression expression);

        protected abstract void VisitBlock(BlockStatement statement);

        protected abstract void VisitBreak(BreakStatement statement);

        protected abstract void VisitCase(CaseStatement statement);

        protected abstract void VisitClass(ClassDeclaration classDeclaration);

        protected abstract void VisitConstant(ConstantExpression expression);

        protected abstract void VisitConstructor(ConstructorDeclaration constructorDeclaration);

        protected abstract void VisitContinue(ContinueStatement statement);

        protected void VisitDeclaration(Declaration node)
        {
            switch (node)
            {
                case ClassDeclaration classDecl:
                    VisitClass(classDecl);
                    break;
                case FieldDeclaration fieldDecl:
                    VisitField(fieldDecl);
                    break;
                case ConstructorDeclaration ctorDecl:
                    VisitConstructor(ctorDecl);
                    break;
                case PropertyDeclaration propDecl:
                    VisitProperty(propDecl);
                    break;
                case ParameterDeclaration paramDecl:
                    VisitParameter(paramDecl);
                    break;
                case MethodDeclaration methodDecl:
                    VisitMethod(methodDecl);
                    break;
                case VariableDeclaration varDecl:
                    VisitVariable(varDecl);
                    break;
            }
        }

        protected void VisitDocument(SourceDocument sourceDocument)
        {
            foreach (var node in sourceDocument.Children)
            {
                Visit(node);
            }
        }

        protected abstract void VisitElse(ElseStatement statement);

        protected abstract void VisitEmpty(EmptyStatement statement);

        protected void VisitExpression(Expression expression)
        {
            switch (expression)
            {
                case ArrayAccessExpression arrayAccess:
                    VisitArrayAccess(arrayAccess);
                    break;
                case BinaryExpression binary:
                    VisitBinary(binary);
                    break;
                case ConstantExpression constant:
                    VisitConstant(constant);
                    break;
                case IdentifierExpression identifier:
                    VisitIdentifier(identifier);
                    break;
                case LambdaExpression lambda:
                    VisitLambda(lambda);
                    break;
                case MethodCallExpression methodCall:
                    VisitMethodCall(methodCall);
                    break;
                case NewExpression newExpr:
                    VisitNew(newExpr);
                    break;
                case ReferenceExpression reference:
                    VisitReference(reference);
                    break;
                case UnaryExpression unary:
                    VisitUnary(unary);
                    break;
            }
        }

        protected abstract void VisitField(FieldDeclaration fieldDeclaration);

        protected abstract void VisitFor(ForStatement statement);

        protected abstract void VisitIdentifier(IdentifierExpression expression);

        protected abstract void VisitIf(IfStatement statement);

        protected abstract void VisitLambda(LambdaExpression expression);

        protected abstract void VisitLogical(BinaryExpression expression);

        protected abstract void VisitMethod(MethodDeclaration methodDeclaration);

        protected abstract void VisitMethodCall(MethodCallExpression expression);

        protected abstract void VisitNew(NewExpression expression);

        protected abstract void VisitParameter(ParameterDeclaration parameterDeclaration);

        protected abstract void VisitProperty(PropertyDeclaration propertyDeclaration);

        protected abstract void VisitReference(ReferenceExpression expression);

        protected void VisitStatement(Statement statement)
        {
            switch (statement)
            {
                case BlockStatement block:
                    VisitBlock(block);
                    break;
                case BreakStatement breakStmt:
                    VisitBreak(breakStmt);
                    break;
                case CaseStatement caseStmt:
                    VisitCase(caseStmt);
                    break;
                case ContinueStatement continueStmt:
                    VisitContinue(continueStmt);
                    break;
                case ElseStatement elseStmt:
                    VisitElse(elseStmt);
                    break;
                case EmptyStatement emptyStmt:
                    VisitEmpty(emptyStmt);
                    break;
                case ForStatement forStmt:
                    VisitFor(forStmt);
                    break;
                case IfStatement ifStmt:
                    VisitIf(ifStmt);
                    break;
                case SwitchStatement switchStmt:
                    VisitSwitch(switchStmt);
                    break;
                case WhileStatement whileStmt:
                    VisitWhile(whileStmt);
                    break;
            }
        }

        protected abstract void VisitSwitch(SwitchStatement statement);

        protected abstract void VisitUnary(UnaryExpression expression);

        protected abstract void VisitVariable(VariableDeclaration variableDeclaration);

        protected abstract void VisitWhile(WhileStatement statement);

    }
}
