![Conjecture Banner](assets/conjecture-banner.png)

[![CI](https://github.com/kommundsen/Conjecture/actions/workflows/ci.yml/badge.svg)](https://github.com/kommundsen/Conjecture/actions/workflows/ci.yml)
[![Docs](https://github.com/kommundsen/Conjecture/actions/workflows/docs.yml/badge.svg)](https://github.com/kommundsen/Conjecture/actions/workflows/docs.yml)
[![Release](https://github.com/kommundsen/Conjecture/actions/workflows/release.yml/badge.svg)](https://github.com/kommundsen/Conjecture/actions/workflows/release.yml)
[![Docs](https://img.shields.io/badge/docs-ommundsen.dev-blue)](https://ommundsen.dev/Conjecture/)

[![Conjecture.Core](https://img.shields.io/nuget/v/Conjecture.Core?label=Conjecture.Core)](https://www.nuget.org/packages/Conjecture.Core)
[![Conjecture.Xunit.V3](https://img.shields.io/nuget/v/Conjecture.Xunit.V3?label=Xunit.V3)](https://www.nuget.org/packages/Conjecture.Xunit.V3)
[![Conjecture.NUnit](https://img.shields.io/nuget/v/Conjecture.NUnit?label=NUnit)](https://www.nuget.org/packages/Conjecture.NUnit)
[![Conjecture.MSTest](https://img.shields.io/nuget/v/Conjecture.MSTest?label=MSTest)](https://www.nuget.org/packages/Conjecture.MSTest)

Property-based testing for .NET. You write a rule that your code should follow, and Conjecture tries to break it with generated input. When it finds a failure, it shrinks the input to a small example.

It works with xUnit v3, NUnit and MSTest, and is based on Python's [Hypothesis](https://github.com/HypothesisWorks/hypothesis).

- [Documentation](https://ommundsen.dev/Conjecture/)
- [Playground](https://ommundsen.dev/Conjecture/playground/): try it in your browser
- [Changelog](CHANGELOG.md)

## Contributing

Bug reports, ideas and pull requests are welcome. You need the .NET 10 SDK:

```bash
dotnet build src/
dotnet test src/
```

See [CONTRIBUTING.md](CONTRIBUTING.md) for the rest.

## License

The source code is under [MPL-2.0](LICENSE.txt), the NuGet packages under [MIT](LICENSE-MIT.txt).
