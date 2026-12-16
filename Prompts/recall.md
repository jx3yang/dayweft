# Recall routing v1

The prompt lives with the on-device adapter in [RecallPanel.swift](../Sources/DayweftApp/RecallPanel.swift). It receives a short question only. A recognized label selects a visible filter. Unrecognized output and inference errors leave the answer hidden.

On a compatible test Mac, check these examples against the visible filter, including with an empty timeline. Never use personal history as evaluation data.

| Example | Expected selection |
| --- | --- |
| Where did I leave off? | latest |
| How many starts today? | today |
| Show yesterday's activity | yesterday |
| When was my last editor session? | lastEditor |
| When did I last use the terminal? | lastTerminal |
| Did tests pass? | unknown |
| How long did I code? | unknown |
| Which repository did I work on? | unknown |

A valid but wrong routing decision is still an evaluation failure. Record label accuracy separately from the automated tests for filtering. No language model should generate timestamps or counts.
