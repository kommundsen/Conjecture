// Colors C# well enough for reading. It goes by the look of a word, not by its meaning.
const keywords = `abstract and as async await base bool break byte case catch char checked class const continue decimal
    default delegate do double else enum event explicit extern false field file finally fixed float for foreach get global
    goto if implicit in init int interface internal is lock long namespace new nint not null object operator or out
    override params partial private protected public readonly record ref required return sbyte sealed set short sizeof
    stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using value var
    virtual void volatile when where while with yield`.split(/\s+/).join('|');

const tokens = new RegExp([
    String.raw`(?<comment>\/\/.*|\/\*[^]*?(?:\*\/|$))`,
    String.raw`(?<string>\$*"""[^]*?(?:"""|$)|(?:\$@|@\$|@)"(?:[^"]|"")*(?:"|$)|\$?"(?:\\.|[^"\\\n])*"?|'(?:\\.|[^'\\\n])+')`,
    String.raw`(?<number>\b(?:0[xXbB][\da-fA-F_]+|\d[\d_]*(?:\.\d[\d_]*)?(?:[eE][+-]?\d+)?)[a-zA-Z]*\b)`,
    String.raw`(?<keyword>(?<!@)\b(?:${keywords})\b)`,
    String.raw`(?<method>\b[A-Za-z_]\w*(?=\())`,
    String.raw`(?<type>(?<!\.)\b[A-Z]\w*)`,
].join('|'), 'g');

/** Returns nodes that show the code in color. */
export function highlight(source) {
    const nodes = [];
    let end = 0;
    for (const match of source.matchAll(tokens)) {
        const [kind] = Object.entries(match.groups).find(([, text]) => text !== undefined);
        const span = document.createElement('span');
        span.className = kind;
        span.textContent = match[0];
        nodes.push(source.slice(end, match.index), span);
        end = match.index + match[0].length;
    }
    nodes.push(source.slice(end));
    return nodes;
}
