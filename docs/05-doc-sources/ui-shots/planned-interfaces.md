# Planned interfaces (SDS 4.2 wireframes)

WU-DOC-P1-SDS-ALL-SHOTS. SDS 4.2 embeds an image for every interface. An interface listed here is not implemented in
the system yet: SDS 4.2 embeds a separately rendered wireframe that carries a "Planned interface" banner (never the
SRS 4.5 image, ADR-295), with the caption "Wireframe – planned interface". Every other
interface must have a real screenshot in `system/`; DocGen reports `OUTPUT_UI_IMAGE_MISSING` when it has none.

Remove a row as soon as the interface is implemented and captured. Only the first column is read by DocGen.

| Interface | Name | Why it is planned |
|---|---|---|
| 8.69 | Standard Document Page Template | The shared document page component exists (`shared/document-page`), but no module screen uses it yet; document screens build their own layout. |
