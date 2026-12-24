### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
DCJSON001 | DockCore.Json | Error | Select a property directly on the lambda parameter
DCJSON002 | DockCore.Json | Error | Use constant JSON field options
DCJSON003 | DockCore.Json | Error | Return a single chain from Configure
DCJSON004 | DockCore.Json | Error | Use unique discriminator values and concrete variant types
DCJSON005 | DockCore.Json | Error | Use a non-generic top-level partial contract for generation
DCJSON006 | DockCore.Json | Error | Use a factory that does not capture the contract or builder
DCJSON007 | DockCore.Json | Error | Keep one generated contract per type and one visible parent per extension
DCJSON008 | DockCore.Json | Error | Map a model only to a contract for that model
DCJSON009 | DockCore.Json | Error | Keep one parent discriminator contract per generated variant
DCJSON010 | DockCore.Json | Error | Extend only explicitly open discriminator contracts
DCJSON011 | DockCore.Json | Error | Declare a local partial contract for each extension variant
DCJSON012 | DockCore.Json | Error | Use AllowExtensions once on a model discriminator
DCJSON013 | DockCore.Json | Error | Check the selected object creation mode
DCJSON014 | DockCore.Json | Error | Check field composition, cycles and duplicate names
DCJSON015 | DockCore.Json | Error | Use readable property names in creation factories
DCJSON016 | DockCore.Json | Error | Match the declared type when reading a parameter
DCJSON017 | DockCore.Json | Warning | Preserve nullable reference annotations for optional fields
DCJSON018 | DockCore.Json | Info | Prefer nameof for creation parameter names
DCJSON019 | DockCore.Json | Error | Use the generated fields type of the current contract
DCJSON020 | DockCore.Json | Warning | Exclude declarative Configure methods from code coverage
