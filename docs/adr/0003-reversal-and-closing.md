# 3. Corrections by red storno; year closing via 710/702/701

**Status:** accepted (2026-12-04)

## Decision
- **Storno.** Posted entries are immutable. A reversal posts the same accounts and sides with
  negative amounts (červené storno), so turnovers are not inflated. Lines may therefore carry
  negative amounts.
- **Year closing** runs in one transaction:
  1. Lock all periods.
  2. Close result accounts to 710 and move the result to 702.
  3. Close balance-sheet accounts to 702.
  4. Create the next year if it doesn't exist.
  5. Open its balance-sheet accounts via 701, with the result on 431.
  6. Mark the year closed.
- **Reopening** deletes the generated entries (found by `ExternalReference = closing:{yearId}`).
  It is refused once the next year is closed.
