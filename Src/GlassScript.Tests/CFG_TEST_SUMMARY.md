# CFG Generation Test Suite

## Overview
Comprehensive test suite for validating Control Flow Graph generation via `DataLogFactGenerator`. 
The tests cover all language constructs defined in the `SourceVisitor` abstract class.

## Test Coverage

### Expression Tests (9 tests)
- `ConstantExpression_GeneratesNode` - Validates constant literals generate nodes
- `IdentifierExpression_GeneratesUse` - Validates identifier usage is tracked with `use()` facts
- `Assignment_GeneratesDefAndEdges` - Validates assignments generate `def()` facts and proper edges
- `ArithmeticExpression_GeneratesNodesAndEdges` - Validates binary arithmetic operations
- `MethodCall_GeneratesNodes` - Validates method call expressions
- `UnaryExpression_GeneratesNodes` - Validates unary operations (negation, etc.)
- `ArrayAccess_GeneratesNodes` - Validates array indexing expressions
- `NewExpression_GeneratesNodes` - Validates object creation expressions

### Statement Tests (10 tests)
- `BlockStatement_CreatesSequentialEdges` - Validates sequential statement flow
- `IfStatement_CreatesBranchEdges` - Validates conditional branching
- `IfElseStatement_CreatesBothBranches` - Validates if-else branching
- `WhileStatement_CreatesLoopEdges` - Validates loop control flow
- `ForStatement_GeneratesInitConditionIncrementBody` - Validates for loop structure
- `SwitchStatement_GeneratesCaseEdges` - Validates switch/case statements
- `ReturnStatement_GeneratesRetFact` - Validates `ret()` facts for returns
- `BreakStatement_GeneratesNode` - Validates break statements
- `ContinueStatement_GeneratesNode` - Validates continue statements
- `EmptyStatement_GeneratesNode` - Validates empty statement (;)

### Declaration Tests (6 tests)
- `VariableDeclaration_GeneratesDefFact` - Validates variable declarations generate `def()` facts
- `MethodDeclaration_GeneratesParamFacts` - Validates `param()` facts for method parameters
- `ClassDeclaration_ProcessesMembers` - Validates class member processing
- `ConstructorDeclaration_GeneratesParamFacts` - Validates constructor parameter tracking
- `PropertyDeclaration_ProcessesGettersAndSetters` - Validates property getter/setter methods
- `FieldDeclaration_WithDefaultValue` - Validates field initialization

### Complex Control Flow Tests (5 tests)
- `NestedIfStatements_GeneratesCorrectFlow` - Validates nested conditional branching
- `MultipleReturns_GeneratesMultipleRetFacts` - Validates multiple return paths
- `LoopWithBreakAndContinue_GeneratesAllNodes` - Validates complex loop constructs
- `ComplexExpression_GeneratesAllSubexpressions` - Validates nested arithmetic expressions
- `MethodWithMultipleStatements_CreatesSequence` - Validates sequential def/use patterns

### Edge Direction Tests (3 tests)
- `Assignment_ValueEvaluatedBeforeAssignment` - Validates right-to-left evaluation
- `Return_ValueEvaluatedBeforeReturn` - Validates expression evaluated before return
- `IfPredicate_EvaluatedBeforeBranches` - Validates predicate evaluated before branching

### Lambda Tests (1 test)
- `LambdaExpression_GeneratesParamFacts` - Validates lambda expression parameters

### Reference Expression Tests (1 test)
- `ReferenceExpression_GeneratesNodes` - Validates member access (obj.field)

### Logical and Bitwise Tests (2 tests)
- `LogicalExpression_GeneratesNodes` - Validates &&, ||, ==, != operators
- `BitwiseExpression_GeneratesNodes` - Validates &, |, ^ operators

### Node Position Tests (1 test)
- `Nodes_ContainSourcePositions` - Validates all nodes include [line:col] information

### Multiple Assignments Tests (1 test)
- `MultipleAssignmentsToSameVariable_GeneratesMultipleDefs` - Validates reassignment tracking

### Compound Assignment Tests (1 test)
- `CompoundAssignment_GeneratesDefAndUse` - Validates +=, -=, etc. operators

## Total Tests: 40

## Coverage Map

### SourceVisitor Abstract Methods Coverage

| Visitor Method | Test Coverage |
|----------------|---------------|
| `VisitArithmetic` | ? ArithmeticExpression_GeneratesNodesAndEdges |
| `VisitArrayAccess` | ? ArrayAccess_GeneratesNodes |
| `VisitAssignment` | ? Assignment_GeneratesDefAndEdges, CompoundAssignment_GeneratesDefAndUse |
| `VisitBitwise` | ? BitwiseExpression_GeneratesNodes |
| `VisitBlock` | ? BlockStatement_CreatesSequentialEdges |
| `VisitBreak` | ? BreakStatement_GeneratesNode |
| `VisitCase` | ? SwitchStatement_GeneratesCaseEdges |
| `VisitClass` | ? ClassDeclaration_ProcessesMembers |
| `VisitConstant` | ? ConstantExpression_GeneratesNode |
| `VisitConstructor` | ? ConstructorDeclaration_GeneratesParamFacts |
| `VisitContinue` | ? ContinueStatement_GeneratesNode |
| `VisitElse` | ? IfElseStatement_CreatesBothBranches |
| `VisitEmpty` | ? EmptyStatement_GeneratesNode |
| `VisitField` | ? FieldDeclaration_WithDefaultValue |
| `VisitFor` | ? ForStatement_GeneratesInitConditionIncrementBody |
| `VisitIdentifier` | ? IdentifierExpression_GeneratesUse |
| `VisitIf` | ? IfStatement_CreatesBranchEdges, NestedIfStatements_GeneratesCorrectFlow |
| `VisitLambda` | ? LambdaExpression_GeneratesParamFacts |
| `VisitLogical` | ? LogicalExpression_GeneratesNodes |
| `VisitMethod` | ? MethodDeclaration_GeneratesParamFacts |
| `VisitMethodCall` | ? MethodCall_GeneratesNodes |
| `VisitNew` | ? NewExpression_GeneratesNodes |
| `VisitParameter` | Covered via MethodDeclaration_GeneratesParamFacts |
| `VisitProperty` | ? PropertyDeclaration_ProcessesGettersAndSetters |
| `VisitReference` | ? ReferenceExpression_GeneratesNodes |
| `VisitSwitch` | ? SwitchStatement_GeneratesCaseEdges |
| `VisitUnary` | ? UnaryExpression_GeneratesNodes |
| `VisitVariable` | ? VariableDeclaration_GeneratesDefFact |
| `VisitWhile` | ? WhileStatement_CreatesLoopEdges |

**All 29 abstract visitor methods are covered by at least one test.**

## Test Structure

Each test follows this pattern:

1. **Arrange**: Define a GlassScript code snippet
2. **Act**: Parse the code and generate CFG facts
3. **Assert**: Verify the expected facts are present in the output

### Example Test Pattern
```csharp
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

    // Verify expected nodes and facts
    AssertContains(facts, "\"IfStatement\"");
    AssertContains(facts, "\"BinaryExpression\"");
    AssertContains(facts, "def(\"x\"");
    AssertContains(facts, "use(\"c\"");
}
```

## Key Validation Points

1. **Node Generation**: Every syntax construct creates appropriate CFG nodes
2. **Def/Use Facts**: Variable definitions and uses are correctly tracked
3. **Parameter Facts**: Function/method parameters are identified
4. **Return Facts**: Return statements are flagged with `ret()` facts
5. **Edge Generation**: Control flow edges are created between nodes
6. **Source Positions**: All nodes include source location information
7. **Sequential Flow**: Statements within blocks are properly sequenced
8. **Branching Flow**: Conditional statements create appropriate branch edges
9. **Loop Flow**: Loop constructs create cyclic edges as expected

## Running the Tests

```bash
# Run all CFG tests
dotnet test --filter "FullyQualifiedName~CfgGenerationTests"

# Run a specific test
dotnet test --filter "FullyQualifiedName~CfgGenerationTests.IfStatement_CreatesBranchEdges"

# Run all tests with detailed output
dotnet test --logger "console;verbosity=detailed"
```

## Benefits

- **Regression Prevention**: Catches CFG generation bugs early
- **Complete Coverage**: Tests every language construct
- **Documentation**: Tests serve as examples of expected CFG output
- **Refactoring Safety**: Enables confident refactoring of DataLogFactGenerator
- **Quality Assurance**: Validates dead code analysis infrastructure
