// Simple structural test (works with --evaluate)
// Tests function summaries without arithmetic

func foo() {
    return 1;
}

func bar() {
    foo();
}

func main() {
    bar();
}
