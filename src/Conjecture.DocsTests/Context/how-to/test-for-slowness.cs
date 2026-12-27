public static class Parser
{
    public static int Parse(string text) => text.Length;
}


static SearchTree MakeDeepTree(int size) => SearchTree.From([.. Enumerable.Range(1, size)]);