# Inferus Contributing Guidelines

Generally we follow [upstream's PR guidelines](https://docs.spacestation14.com/en/general-development/codebase-info/pull-request-guidelines.html) for code quality and such.

Importantly do not make webedits, copied verbatim from above:
> Do not use GitHub's web editor to create PRs. PRs submitted through the web editor may be closed without review.

Upstream is the [Wizard's Den](https://github.com/space-wizards/space-station-14) repository that we run on.

## Codebase conventions

This section is mostly borrowed from Funky Station.

Between each fork and downstream of Space Station 14, you'll often notice that each codebase has specific ways of doing things. This is a (hopefully) comprehensive guide on how Inferus should organize its codebase, and a more general guide of what we do and don't want when creating and porting content.

Some of this information is repeated from WizDen's conventions, and a lot of information between each holds true. I've tried to get the most important information down here, but there's no harm in reading the other two articles. Especially WizDen's, since the information there is true of the entire codebase rather than Funky-specific conventions.

## Content brought to Inferus should match our licenses

Inferus is licensed under both the MIT License and the AGPLv3 License. Any code ported or made for Inferus must also be MIT or AGPLv3. Exceptions to other compliant licenses may only be granted after talking to the maintainers and hosts, though this is generally not reliable.

## Content must be properly namespaced

A "namespace" is a subfolder in the game's directories that represents content not made by WizDen.

All content PRed to Inferus must be in a downstream's namespace. If it is wholly original work, then it must be under _Inferus. If you are porting something, then the content should remain in its respective downstream namespace. For example, if I am porting something from Ephemeral Space, then the code should remain in the _ES namespace. If a codebase you are porting from does not namespace their own content, then please create a namespace for them.

## Warning

Content being ported does not mean that these conventions do not apply. Please make sure any ported content still follows all of these, which may mean that you need to edit or refactor ported systems.

This includes assets, such as audio, RSIs, XAML pages, and text files.

## Use partial classes to namespace clean C# edits

If you are adding a new method to an already existing upstream class (either from WizDen or another namespace), you may be asked to move it to a partial class under our namespace. This means you would create a new file in our file structure, and then change the namespace declaration to match the original system. This allows you to cleanly extend the class and its using directives without having to copy paste everything over.

For example, if I want to add a new method called AddTabbyStripes() to the upstream CatSystem, I would not create the method in Content.Server/Cats/CatSystem.cs. Instead, I would create Content.Server/_Inferus/Cats/CatSystem.cs and create my method there. Both classes would become partial, and I would call AddTabbyStripes() in the original system where necessary.

## Use partial prototypes to edit upstream prototypes

Touching non-namespaced prototypes, i.e. the base Wizard's Den YAML, should be avoided where possible. Instead, use partial prototypes to modify them. Partial prototypes are essentially a means for namespaced YAML to override specific attributes for existing prototypes. For more information, see the comments on partialPrototypes.yml in the codebase and the documentation for PartialDirectory in RobustToolbox's IPrototypeManager.

All partial prototypes created for Inferus go under Resources/Prototypes/_Inferus/_Partials/, replicating the file structure for the relevant prototype subdirectories. For example, if you want to make modifications to the lizard plushie, whose prototype is in Resources/Prototypes/Entities/Objects/Fun/Plushies/plushies.yml, you would create Resources/Prototypes/_Inferus/_Partials/Entities/Objects/Fun/Plushies/plushies.yml (if it doesn't already exist) and add the partial prototype to it. Keep partial prototypes within a file in the same order they are upstream.

If, for whatever reason, you are unable to use partial prototypes for a particular edit, make sure you use comments to make it clear that they were edited by Inferus.

## Use the Inferus prefix for new prototypes and locale

When creating a new prototype for Inferus, prefix the prototype's ID with Inferus (e.g. InferusFlaregunAdvanced, not just FlaregunAdvanced). Similarly, new locale strings should be prefixed with inferus- (e.g. inferus-flaregun-empty).

## Note

As a side note in regards to naming prototypes, write acronyms and initialisms in ALL CAPS (e.g. InferusClothingEyesGlassesQM, InferusAMEShieldingAdvanced, InferusSwordHOS).

If a new prototype would wholly replace an existing one (such as a job's jumpsuits being swapped out for a new wardrobe of clothing prototypes), you should add abstract: true to it using partial prototypes. Alternatively, a file that containly only deprecated prototypes can be ignored by adding the file path to ignoredPrototypes.yml.

You can also add a line in migration.yml to migrate the old entity to the new one, for example adding the line ClothingOuterWinterHos: InferusClothingOuterWinterHOS. Migrations can be a little finicky, and are supposed to be a "temporary" solution, though, so use them sparingly.
Also use it with classes that replace upstream functionality

Additionally, if you're writing a new system that entirely replaces something upstream (such as a new HandsSystem, for example), use the Inferus prefix to differentiate it (e.g. InferusHandsSystem).

## Sprites should adhere to the Inferus palette

This is taken from Funky Station, their artstyle applies to this.

We use a modified version of the SPLENDOR AAP palette, which you can find [here](https://github.com/vectorassembly/splendorstation/tree/main). Try to make sure you're using the newest version, since there will be more colors available. We also have a [beginner's guide](https://ellipsus.com/read/1JlZabybZn7IYUS26Y5agz/Funky-Art-Contribution-Beginners-Guide) to contributing art.

## Content should be properly commented

You should have comments explaining why and what your code is doing, rather than assuming that code is self-documenting. Readable variable and class names are always good practice, but none of us are omnipresent and can immediately understand what you intended to do. Commenting your code helps lessen the burden on both your fellow contributors and maintainers.

All methods, including event methods, that you make (and port!) should have a comment explaining what they are doing. Line-by-line comments should be used as needed, and are not inherently required. If your code requires a lot of line-by-comments to be understandable, you might want to consider breaking it up into multiple methods and summarizing those.

## Comment changes made outside of _Inferus

If you alter code, you must leave a comment to indicate that the code was altered and why it was altered. This is to prevent confusion during upstream merges and to ensure your edits do not get accidentally deleted. You may use inline edits to showcase how one line of code was changed, or start and end to indicate that an entire block was changed.

Building off of the prior section, it is especially important that you document why you edited something. If a maintainer does not understand why something was edited originally, and a refactor is pulled downwards, then it is likely that they will revert the change entirely. We need to understand why changes were done originally to be able to recreate them when systems are entirely refactored.

# Mapping

This is an unfinished section. Come back another time!

# Before you submit

Double-check your diff on GitHub before submitting: look for unintended commits or changes and remove accidental whitespace or line-ending changes.

Additionally for long-lasting PRs, if you see `RobustToolbox` in the changed files you have to revert it, use `git checkout upstream/master RobustToolbox` (replacing `upstream` with the name of your Inferus remote)

# Changelogs

By default, any changelogs goes in the Inferus changelog.

# Additional resources

If you are new to contributing to SS14 in general, have a look at the [SS14 docs](https://docs.spacestation14.io/)!

## AI-Generated Content
AI-generated sprites, audio, and artistic content is strictly ***FORBIDDEN*** and *will* result in an automatic closure of your PR.
Using AI to assist in code is *allowed*, but should not replace your own ability to write code, or be creative.

# The End
Following these guidelines helps us increase review turnaround time, so be sure to review all linked documents in full!

The last major Inferus guidelines update was on **November 1st, 2026**.

The last major Wizard's Den guidelines update was on **December 6th, 2025**.

### Why is this here?
We put this here so that GitHub will notify you when submitting a pull request that the PR guidelines have changed, if you haven't read the latest version.
