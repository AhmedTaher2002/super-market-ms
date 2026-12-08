# Platform default catalogue - sources and licence

`default-catalog.json` ships with the application and is loaded once, during setup, so a new
installation opens with the everyday Egyptian grocery, household and personal-care items on the
shelf. It is data, not sample content: every row is a real product with a real retail barcode.

## Food rows (2,431)

- Source: Open Food Facts, the Egypt-tagged export
  (`https://search.openfoodfacts.org/search?q=countries:"en:egypt"`, 4,863 products, fetched in full).
- Filter applied: barcode present and checksum-valid (EAN-8 / UPC-A / EAN-13), a product name and a
  brand. Names that were only digits or symbols were dropped.
- Licence: Open Database License (ODbL) 1.0, https://opendatacommons.org/licenses/odbl/1-0/.
  Open Food Facts: https://world.openfoodfacts.org. Attribution and share-alike apply to the
  database; this file is shipped as-is and this notice travels with it.
- No price is stored. Open Food Facts carries no Egyptian retail price, so `BasePrice` and `Cost`
  are zero by design. A shop sets its own prices.

## Household and personal-care rows (169)

- Source: Egyptian retailer product listings aggregated by pricelens.store, whose product pages
  publish the GTIN of the item they price. Example:
  `https://pricelens.store/en/products/ariel-automatic-gel-detergent-clean-fresh-3-liters`,
  barcode 8001090421548; the product imagery on that page is served from Seoudi Supermarket's own
  catalogue.
- Categories covered: laundry and cleaning, shampoo / soap / toothpaste, tissues and toilet paper,
  diapers. Food-only databases do not carry these, which is why they come from retailer listings.
- Cross-check: the Open Beauty Facts and Open Products Facts Egypt exports
  (https://world.openbeautyfacts.org, https://world.openproductsfacts.org, ODbL 1.0) were also pulled
  (257 + 225 rows) and used to confirm brand and pack shape where a row overlapped.

## What is not in the file

- No invented barcode, price, brand or Arabic name. Where a field was unknown it was left empty.
- Arabic product names appear only where the Arabic form was certain. The product table has a single
  name column, so the loader writes the source name; Arabic rows are kept in the file for the day the
  table gains a second column.
