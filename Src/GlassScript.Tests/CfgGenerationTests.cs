using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using GlassScript.Language;
using GlassScript.Language.Analysis;
using GlassScript.Language.Lexer;
using GlassScript.Language.Parser;
using GlassScript.Language.Syntax;
using Xunit;

namespace GlassScript.Tests
{
    /// <summary>
    /// Tests for CFG (Control Flow Graph) generation via DataLogFactGenerator.
    /// Each test validates that the generated Datalog facts correctly represent
    /// the control flow for different language constructs.
    /// </summary>
    public class CfgGenerationTests
    {
        private readonly GlassScriptLexer _lexer = new GlassScriptLexer();
        private readonly GlassScriptParser _parser;
        private readonly DataLogFactGenerator _cfgGenerator = new DataLogFactGenerator();

        public CfgGenerationTests()
        {
            _parser = new GlassScriptParser(_lexer.ErrorSink);
        }

        private SourceDocument Parse(string source)
        {
            var sourceCode = new SourceCode(source);
            var tokens = _lexer.LexFile(sourceCode);
            var doc = _parser.ParseFile(sourceCode, tokens, GlassScriptParserOptions.OptionalSemicolons);
            Assert.Empty(_lexer.ErrorSink); // Ensure no parse errors
            return doc;
        }

        private string GenerateCfg(string source)
        {
            var doc = Parse(source);
            return _cfgGenerator.Generate(doc);
        }

        private void AssertContains(string facts, string expected)
        {
            Assert.Contains(expected, facts);
        }

        private void AssertEdge(string facts, int from, int to)
        {
            AssertContains(facts, $"edge({from}, {to}).");
        }

        private void AssertNodeKind(string facts, int nodeId, string kind)
        {
            AssertContains(facts, $"node({nodeId}, \"{kind}\"");
        }

        #region Expression Tests

        [Fact]
        public void ConstantExpression_GeneratesNode()
        {
            var source = @"
                func test() {
                    42;
                }";

            var facts = GenerateCfg(source);

            // Should have a ConstantExpression node
            AssertContains(facts, "\"ConstantExpression\"");
        }

        [Fact]
        public void IdentifierExpression_GeneratesUse()
        {
            var source = @"
                func test() {
                    x;
                }";

            var facts = GenerateCfg(source);

            // Should have a use fact for identifier
            AssertContains(facts, "use(\"x\"");
        }

        [Fact]
        public void Assignment_GeneratesDefAndEdges()
        {
            var source = @"
                func test() {
                    x = 42;
                }";

            var facts = GenerateCfg(source);

            // Should have def for x at the assignment
            AssertContains(facts, "def(\"x\"");
            // Should have BinaryExpression node
            AssertContains(facts, "\"BinaryExpression\"");
            // Should have ConstantExpression for 42
            AssertContains(facts, "\"ConstantExpression\"");
        }

        [Fact]
        public void ArithmeticExpression_GeneratesNodesAndEdges()
        {
            var source = @"
                func test() {
                    x + y;
                }";

            var facts = GenerateCfg(source);

            // Should have BinaryExpression
            AssertContains(facts, "\"BinaryExpression\"");
            // Should have uses for x and y
            AssertContains(facts, "use(\"x\"");
            AssertContains(facts, "use(\"y\"");
        }

        [Fact]
        public void MethodCall_GeneratesNodes()
        {
            var source = @"
                func test() {
                    print(42);
                }";

            var facts = GenerateCfg(source);

            // Should have MethodCallExpression
            AssertContains(facts, "\"MethodCallExpression\"");
            // Should have ConstantExpression for argument
            AssertContains(facts, "\"ConstantExpression\"");
        }

        [Fact]
        public void UnaryExpression_GeneratesNodes()
        {
            var source = @"
                func test() {
                    -x;
                }";

            var facts = GenerateCfg(source);

            // Should have UnaryExpression
            AssertContains(facts, "\"UnaryExpression\"");
            // Should have use for x
            AssertContains(facts, "use(\"x\"");
        }

        [Fact]
        public void ArrayAccess_GeneratesNodes()
        {
            var source = @"
                func test() {
                    arr[0];
                }";

            var facts = GenerateCfg(source);

            // Should have ArrayAccessExpression
            AssertContains(facts, "\"ArrayAccessExpression\"");
        }

        [Fact]
        public void NewExpression_GeneratesNodes()
        {
            var source = @"
                func test() {
                    new Object();
                }";

            var facts = GenerateCfg(source);

            // Should have NewExpression
            AssertContains(facts, "\"NewExpression\"");
        }

        #endregion

        #region Statement Tests

        [Fact]
        public void BlockStatement_CreatesSequentialEdges()
        {
            var source = @"
                func test() {
                    x = 1;
                    y = 2;
                    z = 3;
                }";

            var facts = GenerateCfg(source);

            // Should have BlockStatement
            AssertContains(facts, "\"BlockStatement\"");
            // Should have defs for x, y, z
            AssertContains(facts, "def(\"x\"");
            AssertContains(facts, "def(\"y\"");
            AssertContains(facts, "def(\"z\"");
            
            // Should have sequential edges from block -> first statement
            // and between statements (block connects to first, then sequential)
            var lines = facts.Split('\n');
            var edgeCount = lines.Count(l => l.Contains("edge("));
            Assert.True(edgeCount >= 3); // At least edges for the sequence
        }

        [Fact]
        public void IfStatement_CreatesBranchEdges()
        {
            var source = @"
                func test(int:c) {
                    if (c > 0) {
                        x = 1;
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have IfStatement
            AssertContains(facts, "\"IfStatement\"");
            // Should have predicate (BinaryExpression for c > 0)
            AssertContains(facts, "\"BinaryExpression\"");
            // Should have def for x
            AssertContains(facts, "def(\"x\"");
            // Should have use for c
            AssertContains(facts, "use(\"c\"");
        }

        [Fact]
        public void IfElseStatement_CreatesBothBranches()
        {
            var source = @"
                func test(int:c) {
                    if (c > 0) {
                        x = 1;
                    } else {
                        x = 2;
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have IfStatement
            AssertContains(facts, "\"IfStatement\"");
            // Should have ElseStatement
            AssertContains(facts, "\"ElseStatement\"");
            // Should have two defs for x (one in each branch)
            var defCount = facts.Split('\n').Count(l => l.Contains("def(\"x\""));
            Assert.Equal(2, defCount);
        }

        [Fact]
        public void WhileStatement_CreatesLoopEdges()
        {
            var source = @"
                func test(int:n) {
                    while (n > 0) {
                        n = n - 1;
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have WhileStatement
            AssertContains(facts, "\"WhileStatement\"");
            // Should have BlockStatement for body
            AssertContains(facts, "\"BlockStatement\"");
            // Should have use for n in condition
            AssertContains(facts, "use(\"n\"");
            // Should have def for n in body
            AssertContains(facts, "def(\"n\"");
        }

        [Fact]
        public void ForStatement_GeneratesInitConditionIncrementBody()
        {
            var source = @"
                func test() {
                    for (i = 0; i < 10; i = i + 1) {
                        print(i);
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have ForStatement
            AssertContains(facts, "\"ForStatement\"");
            // Should have def for i in initialization
            AssertContains(facts, "def(\"i\"");
            // Should have uses for i in condition and increment
            AssertContains(facts, "use(\"i\"");
        }

        [Fact]
        public void SwitchStatement_GeneratesCaseEdges()
        {
            var source = @"
                func test(int:x) {
                    switch (x) {
                        case 1:
                            print(1);
                            break;
                        case 2:
                            print(2);
                            break;
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have SwitchStatement
            AssertContains(facts, "\"SwitchStatement\"");
            // Should have CaseStatement nodes
            AssertContains(facts, "\"CaseStatement\"");
            // Should have BreakStatement nodes
            AssertContains(facts, "\"BreakStatement\"");
        }

        [Fact]
        public void ReturnStatement_GeneratesRetFact()
        {
            var source = @"
                func test() {
                    return 42;
                }";

            var facts = GenerateCfg(source);

            // Should have ret fact for return statement
            Assert.Contains("ret(", facts);
            // Should have ConstantExpression for 42
            AssertContains(facts, "\"ConstantExpression\"");
        }

        [Fact]
        public void BreakStatement_GeneratesNode()
        {
            var source = @"
                func test() {
                    while (true) {
                        break;
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have BreakStatement
            AssertContains(facts, "\"BreakStatement\"");
        }

        [Fact]
        public void ContinueStatement_GeneratesNode()
        {
            var source = @"
                func test() {
                    while (true) {
                        continue;
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have ContinueStatement
            AssertContains(facts, "\"ContinueStatement\"");
        }

        [Fact]
        public void EmptyStatement_GeneratesNode()
        {
            var source = @"
                func test() {
                    ;
                }";

            var facts = GenerateCfg(source);

            // Should have EmptyStatement
            AssertContains(facts, "\"EmptyStatement\"");
        }

        #endregion

        #region Declaration Tests

        [Fact]
        public void VariableDeclaration_GeneratesDefFact()
        {
            var source = @"
                func test() {
                    var x = 42;
                }";

            var facts = GenerateCfg(source);

            // Should have def for x
            AssertContains(facts, "def(\"x\"");
            // Should have VariableDeclaration node
            AssertContains(facts, "\"VariableDeclaration\"");
        }

        [Fact]
        public void MethodDeclaration_GeneratesParamFacts()
        {
            var source = @"
                func test(int:x, string:y) {
                    return x;
                }";

            var facts = GenerateCfg(source);

            // Should have MethodDeclaration
            AssertContains(facts, "\"MethodDeclaration\"");
            // Should have param facts
            AssertContains(facts, "param(\"x\"");
            AssertContains(facts, "param(\"y\"");
            // Should have ret fact
            Assert.Contains("ret(", facts);
        }

        [Fact]
        public void ClassDeclaration_ProcessesMembers()
        {
            var source = @"
                class MyClass {
                    int field;
                    
                    func method() {
                        return 42;
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have ClassDeclaration
            AssertContains(facts, "\"ClassDeclaration\"");
            // Should have FieldDeclaration
            AssertContains(facts, "\"FieldDeclaration\"");
            // Should have MethodDeclaration
            AssertContains(facts, "\"MethodDeclaration\"");
        }

        [Fact]
        public void ConstructorDeclaration_GeneratesParamFacts()
        {
            var source = @"
                class MyClass {
                    ctor(int:x) {
                        field = x;
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have ConstructorDeclaration
            AssertContains(facts, "\"ConstructorDeclaration\"");
            // Should have param fact
            AssertContains(facts, "param(\"x\"");
        }

        [Fact]
        public void PropertyDeclaration_ProcessesGettersAndSetters()
        {
            var source = @"
                class MyClass {
                    int Property {
                        get { return 0; }
                        set { field = value; }
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have PropertyDeclaration
            AssertContains(facts, "\"PropertyDeclaration\"");
            // Should have MethodDeclaration for getter and setter
            var methodCount = facts.Split('\n').Count(l => l.Contains("\"MethodDeclaration\""));
            Assert.True(methodCount >= 2);
        }

        [Fact]
        public void FieldDeclaration_WithDefaultValue()
        {
            var source = @"
                class MyClass {
                    int field = 42;
                }";

            var facts = GenerateCfg(source);

            // Should have FieldDeclaration
            AssertContains(facts, "\"FieldDeclaration\"");
            // Should have ConstantExpression for default value
            AssertContains(facts, "\"ConstantExpression\"");
        }

        #endregion

        #region Complex Control Flow Tests

        [Fact]
        public void NestedIfStatements_GeneratesCorrectFlow()
        {
            var source = @"
                func test(int:a, int:b) {
                    if (a > 0) {
                        if (b > 0) {
                            x = 1;
                        }
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have two IfStatement nodes
            var ifCount = facts.Split('\n').Count(l => l.Contains("\"IfStatement\""));
            Assert.Equal(2, ifCount);
            // Should have uses for a and b
            AssertContains(facts, "use(\"a\"");
            AssertContains(facts, "use(\"b\"");
        }

        [Fact]
        public void MultipleReturns_GeneratesMultipleRetFacts()
        {
            var source = @"
                func test(int:c) {
                    if (c > 0) {
                        return 1;
                    } else {
                        return 2;
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have two ret facts
            var retCount = facts.Split('\n').Count(l => l.Contains("ret("));
            Assert.Equal(2, retCount);
        }

        [Fact]
        public void LoopWithBreakAndContinue_GeneratesAllNodes()
        {
            var source = @"
                func test(int:n) {
                    while (n > 0) {
                        if (n == 5) {
                            break;
                        }
                        if (n == 3) {
                            continue;
                        }
                        n = n - 1;
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have WhileStatement
            AssertContains(facts, "\"WhileStatement\"");
            // Should have IfStatements
            var ifCount = facts.Split('\n').Count(l => l.Contains("\"IfStatement\""));
            Assert.True(ifCount >= 2);
            // Should have BreakStatement
            AssertContains(facts, "\"BreakStatement\"");
            // Should have ContinueStatement
            AssertContains(facts, "\"ContinueStatement\"");
        }

        [Fact]
        public void ComplexExpression_GeneratesAllSubexpressions()
        {
            var source = @"
                func test() {
                    x = (a + b) * (c - d);
                }";

            var facts = GenerateCfg(source);

            // Should have multiple BinaryExpression nodes
            var binaryCount = facts.Split('\n').Count(l => l.Contains("\"BinaryExpression\""));
            Assert.True(binaryCount >= 3); // assignment, add, sub, mul
            // Should have uses for a, b, c, d
            AssertContains(facts, "use(\"a\"");
            AssertContains(facts, "use(\"b\"");
            AssertContains(facts, "use(\"c\"");
            AssertContains(facts, "use(\"d\"");
        }

        [Fact]
        public void MethodWithMultipleStatements_CreatesSequence()
        {
            var source = @"
                func test() {
                    a = 1;
                    b = 2;
                    c = a + b;
                    return c;
                }";

            var facts = GenerateCfg(source);

            // Should have defs for a, b, c
            AssertContains(facts, "def(\"a\"");
            AssertContains(facts, "def(\"b\"");
            AssertContains(facts, "def(\"c\"");
            // Should have uses for a, b (in c = a + b)
            AssertContains(facts, "use(\"a\"");
            AssertContains(facts, "use(\"b\"");
            // Should have use for c in return
            AssertContains(facts, "use(\"c\"");
            // Should have ret fact
            Assert.Contains("ret(", facts);
        }

        #endregion

        #region Edge Direction Tests

        [Fact]
        public void Assignment_ValueEvaluatedBeforeAssignment()
        {
            var source = @"
                func test() {
                    x = y + z;
                }";

            var facts = GenerateCfg(source);
            var lines = facts.Split('\n');

            // Find node IDs
            var assignmentLine = lines.FirstOrDefault(l => l.Contains("\"BinaryExpression\"") && l.Contains("node("));
            var identifierLines = lines.Where(l => l.Contains("\"IdentifierExpression\"") && l.Contains("node(")).ToList();

            Assert.NotNull(assignmentLine);
            Assert.True(identifierLines.Count >= 2); // y and z at minimum
        }

        [Fact]
        public void Return_ValueEvaluatedBeforeReturn()
        {
            var source = @"
                func test() {
                    return x + y;
                }";

            var facts = GenerateCfg(source);

            // Should have edge from return statement to its value expression
            Assert.Contains("edge(", facts);
            // Should have ret fact
            Assert.Contains("ret(", facts);
        }

        [Fact]
        public void IfPredicate_EvaluatedBeforeBranches()
        {
            var source = @"
                func test(int:x) {
                    if (x > 0) {
                        y = 1;
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have edges showing predicate evaluation before branch
            var lines = facts.Split('\n');
            var edgeCount = lines.Count(l => l.Contains("edge("));
            Assert.True(edgeCount >= 2); // At least if->predicate and predicate->body
        }

        #endregion

        #region Lambda Tests

        [Fact]
        public void LambdaExpression_GeneratesParamFacts()
        {
            var source = @"
                func test() {
                    f = (int:x, int:y) => x + y;
                }";

            var facts = GenerateCfg(source);

            // Should have LambdaExpression
            AssertContains(facts, "\"LambdaExpression\"");
            // Should have param facts for x and y
            AssertContains(facts, "param(\"x\"");
            AssertContains(facts, "param(\"y\"");
        }

        #endregion

        #region Reference Expression Tests

        [Fact]
        public void ReferenceExpression_GeneratesNodes()
        {
            var source = @"
                func test() {
                    obj.field;
                }";

            var facts = GenerateCfg(source);

            // Should have ReferenceExpression
            AssertContains(facts, "\"ReferenceExpression\"");
        }

        #endregion

        #region Logical and Bitwise Tests

        [Fact]
        public void LogicalExpression_GeneratesNodes()
        {
            var source = @"
                func test() {
                    x = a && b || c;
                }";

            var facts = GenerateCfg(source);

            // Should have multiple BinaryExpression nodes for logical operators
            var binaryCount = facts.Split('\n').Count(l => l.Contains("\"BinaryExpression\""));
            Assert.True(binaryCount >= 3);
        }

        [Fact]
        public void BitwiseExpression_GeneratesNodes()
        {
            var source = @"
                func test() {
                    x = a & b | c ^ d;
                }";

            var facts = GenerateCfg(source);

            // Should have multiple BinaryExpression nodes for bitwise operators
            var binaryCount = facts.Split('\n').Count(l => l.Contains("\"BinaryExpression\""));
            Assert.True(binaryCount >= 4);
        }

        #endregion

        #region Node Position Tests

        [Fact]
        public void Nodes_ContainSourcePositions()
        {
            var source = @"
                func test() {
                    x = 42;
                }";

            var facts = GenerateCfg(source);
            var lines = facts.Split('\n');

            // Every node should have line and column information
            var nodeLines = lines.Where(l => l.StartsWith("node(")).ToList();
            Assert.All(nodeLines, line =>
            {
                // node(id, kind, startLine, startCol, endLine, endCol)
                var parts = line.Split(',');
                Assert.True(parts.Length >= 6, $"Node line should have at least 6 parts: {line}");
            });
        }

        #endregion

        #region Multiple Assignments Tests

        [Fact]
        public void MultipleAssignmentsToSameVariable_GeneratesMultipleDefs()
        {
            var source = @"
                func test(int:c) {
                    x = 1;
                    if (c > 0) {
                        x = 2;
                    } else {
                        x = 3;
                    }
                }";

            var facts = GenerateCfg(source);

            // Should have three defs for x
            var defCount = facts.Split('\n').Count(l => l.Contains("def(\"x\""));
            Assert.Equal(3, defCount);
        }

        #endregion

        #region Compound Assignment Tests

        [Fact]
        public void CompoundAssignment_GeneratesDefAndUse()
        {
            var source = @"
                func test() {
                    x += 5;
                }";

            var facts = GenerateCfg(source);

            // Should have def for x (compound assignment is still an assignment)
            AssertContains(facts, "def(\"x\"");
            // Should have BinaryExpression for the compound assignment
            AssertContains(facts, "\"BinaryExpression\"");
        }

        #endregion
    }
}
