// Starts .NET and returns the functions that it exports.
export async function startEngine(frameworkUrl, onProgress) {
    const { dotnet } = await import(new URL('dotnet.js', frameworkUrl));
    const { getAssemblyExports, getConfig } = await dotnet
        .withModuleConfig({ onDownloadResourceProgress: onProgress })
        .create();
    const { Program } = (await getAssemblyExports(getConfig().mainAssemblyName)).Conjecture.Playground;
    return {
        compile: async source => JSON.parse(await Program.Compile(source)),
        runProperty: async index => JSON.parse(await Program.RunProperty(index)),
    };
}
