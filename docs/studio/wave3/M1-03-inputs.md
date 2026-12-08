# Inputs for M1-03 (Dex) collected from reviews

- Mercy front: net worth = dirty cash + floor(product at wholesale); clean cash excluded (M1-01 R1).
- New rule (economy-designer, M1-02 review A5): when clean cash is $130 or more, mercy fronts are limited to one per day (resets 06:00). systems-designer adds the data key; Sim/Story/Dex.cs enforces it.
- A partial payment to Dex gets the player out (M1-01 A6 accepted).
- Delete LegacyRun.cs, LegacyText.cs and the legacy.* strings when M1-03 lands (writer removes legacy.* from en.json).
