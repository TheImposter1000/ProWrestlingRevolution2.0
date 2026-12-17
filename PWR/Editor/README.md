# Editor
The future editor will edit only explicitly selected default databases using approved rules. No editor writes are implemented yet.

All editable long-form biographies, profiles, descriptions and notes use `PWR.Validation.DescriptiveTextRules` with the 5,000 character maximum per field. Bind WPF input length and validation to the shared limit, provide a length indicator where useful, reject over-limit words/paste/import at the write boundary without silently truncating, retain normal optional/required rules, and allow multiple paragraphs. Keep shorter name/identifier/path field restrictions. Existing over-limit source text must be preserved and flagged for explicit review. Worker and company profile editor and MDB writes remain pending.
