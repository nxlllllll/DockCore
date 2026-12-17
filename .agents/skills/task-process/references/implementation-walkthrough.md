# Implementation walkthrough

Start with the observable change and the path through the components. Explain
the decision that matters most, its trade-off and any limitation. For a small
change a few sentences can cover the entire walkthrough.

## Cover the diff

Use the actual step diff. Link each file in backticks, with line anchors for
the relevant code where possible. Include new files, tests, configuration and
docs. Identify removals by their former paths. Explain each file's role, the
change and how it interacts with the others. For tests name the regression or
guarantee they protect. Separate executed checks from inspection and simulation.

Group repetitive siblings under one explanation. Name each file and highlight
meaningful differences. For example, describe the common behavior of several
`ModuleError` subclasses once. Give a subtype with different serialization or
fallback behavior its own explanation. Never hide a distinct decision in a group.

## Adapt depth

Use the user's questions and prior walkthroughs to estimate familiarity.
Explain unfamiliar or infrequent concepts where they affect the result. For
Kotlin or Android, briefly compare a useful C# equivalent and mention where
the analogy breaks. A familiar idiom needs at most a reminder unless its
behavior changes here. Avoid a syntax lesson for each lambda or import.

For example, if the user knows Koin qualifiers, briefly identify which client
is selected. Spend time on a new cancellation boundary and what a caller
observes when an operation is interrupted.

Default to one concise walkthrough per step. If the user prefers a file at a
time, pause at the requested boundary and record the next file or question.
After a revision revisit only changed explanations and affected interactions.
In a batch keep the same coverage with a short note per step.
