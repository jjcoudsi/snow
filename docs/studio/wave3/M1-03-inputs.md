# Inputs for M1-03 (Dex) collected from reviews

- Mercy front: net worth = dirty cash + floor(product at wholesale); clean cash excluded (M1-01 R1).
- New rule (economy-designer, M1-02 review A5): when clean cash is $130 or more, mercy fronts are limited to one per day (resets 06:00). systems-designer adds the data key; Sim/Story/Dex.cs enforces it.
- A partial payment to Dex gets the player out (M1-01 A6 accepted).
- Delete LegacyRun.cs, LegacyText.cs and the legacy.* strings when M1-03 lands (writer removes legacy.* from en.json).
- Ruling (systems-designer): "first front repaid" means the tab reaches $0. A mercy front taken before payback adds to the tab, so it raises what must be paid before Beach Powder, Brenda/Walt and Lefty unlock.
- Ruling (systems-designer): the deadline, the vig (+$25 per 06:00, opening tab capped at $225) and the 50% take cut apply only to the opening $150 tab. Mercy fronts carry no deadline or vig. The take cut, once it starts, runs until the whole tab is $0.
- Ruling (systems-designer): stashed product counts as "holding product", so no mercy front while any product is carried or stashed (matches dex.json requiresNoProduct and the net-worth rule).
