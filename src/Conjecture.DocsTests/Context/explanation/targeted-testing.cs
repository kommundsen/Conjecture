private static int NodeCount(int[][] graph) => graph.Length;

private static int EdgeCount(int[][] graph) => graph.Sum(x => x.Length);

private readonly int[][] graph = [];
