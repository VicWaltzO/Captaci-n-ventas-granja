# Product

<!-- impeccable:product-schema 1 -->

## Platform

desktop

## Stack

Windows desktop uses .NET 10 WPF. Sales models and calculation rules live in a separate .NET class library so a future client can reuse them. SQLite stores guide drafts locally. Cloud provider and sync API remain undecided.

## Users

The first user is one sales operator working at a Windows PC in the farm. They record sales from paper guides and need the app to work without internet. Later, a phone may be used when the PC is unavailable.

## Product Purpose

Capture and calculate farm sales from the paper guide, including customers, one or more lots by galpón and sex/category, weights, prices, adjustments, payments, and per-guide balance. Save locally first and upload consolidated records to central cloud storage only when internet is available and the operator presses Sync.

## Positioning

Purpose-built for this farm's paper-guide and lot-weighing workflow. It replaces fragile worksheet-per-guide calculations with a local-first capture flow and explicit sync status.

## Operating Context

The guide number is supplied by paper and must be unique. Tara is usually captured per jaba; gross is captured by tanda with its jaba count, usually five and sometimes fewer for the final tanda. A guide may combine lots from multiple galpones with different prices. Payments may be split by method and later applied to a specific pending guide.

## Capabilities and Constraints

- Windows desktop is the v1 platform; one PC and one fixed operator initially.
- Recover drafts after unexpected app/PC closure; confirmed guides can be edited with reason and retained history.
- Guide number comes from the paper guide and must match one of 36 codes: 1A, 1B, 1C through 12A, 12B, 12C. Duplicates must be blocked.
- Capture customers, one or more lots by galpón and sex/category, tara by jaba, gross weight and jaba count by tanda, up to 100 weight rows for each sex, price per lot, adjustments, and multiple payments.
- Buche amount is price/kg × manually entered quantity × buche kg per unit, calculated by lot and summed.
- Reposición is entered as a manual amount. Other adjustments may be automatic or manual with a reason.
- Sync is manual and requires internet; cloud is central backup first. Web consultation and mobile capture come later. Cloud provider has not been chosen.
- Load customers only at launch; do not import historical sales. No printed receipt in v1.
- The first capture surface uses the selected “Mesa clara” direction: Apple-inspired restraint, calm spacing, clear hierarchy, and a persistent result summary. Technology stack remains open.

## Brand Commitments

The current visual direction, selected by the user, takes ARKE's compact dark treatment while preserving the existing navigation and guide workflow. Use charcoal surfaces, compact rows, thin separators, readable text and purposeful color in route icons and Macho/Hembra states. Keep Plus Jakarta Sans and tabular numerals. Remove the repeated dashboard-card treatment and decorative gradients; keep the live guide summary fixed and all guide, sales, customer, and settings behaviors intact. The earlier “Mesa clara” direction is superseded for the app redesign.

## Evidence on Hand

- `VENTAS MODELO.xlsm` is the prior Excel workbook. It has 116 sheets and includes guide generation, calculations, and a consolidated summary. Its formulas show cached errors and its internet macro only saves the local workbook.
- `analisis-funcional-plantilla-ventas.md` maps the workbook's formulas/macros and gaps.
- `docs/prd-ventas-granja.md` records the accepted product framing and the open business rules.

## Product Principles

- Keep every confirmed guide recoverable and unique.
- Make calculation inputs and results visible at capture time.
- Preserve the paper-guide number and lot origin.
- Never require internet to keep recording a sale.
- Make sync status and errors clear to the operator.
