//! A deliberately small Markdown subset for replies. No URI activation,
//! image requests or HTML. The plain representation is used for copying.
use pulldown_cmark::{Event, Options, Parser, Tag, TagEnd};

#[derive(Debug, Default, PartialEq)]
pub struct Row {
    pub text: String,
    pub strong: bool,
    pub code: bool,
    pub depth: usize,
    pub emphasis: bool,
    pub spans: Vec<Span>,
}
#[derive(Debug, PartialEq)]
pub struct Span {
    pub text: String,
    pub strong: bool,
    pub code: bool,
    pub emphasis: bool,
    pub strike: bool,
}

pub fn rows(text: &str) -> Vec<Row> {
    let mut result = Vec::new();
    let mut row = Row::default();
    let mut lists = Vec::new();
    let (mut bold, mut italic, mut strike) = (0u16, 0u16, 0u16);
    let finish = |r: &mut Row, rows: &mut Vec<Row>| {
        if !r.text.is_empty() || r.code {
            rows.push(std::mem::take(r));
        }
    };
    for event in Parser::new_ext(text, Options::ENABLE_STRIKETHROUGH) {
        match event {
            Event::Start(Tag::Heading { .. }) => {
                finish(&mut row, &mut result);
                row.strong = true;
            }
            Event::Start(Tag::List(order)) => {
                finish(&mut row, &mut result);
                lists.push(order);
            }
            Event::End(TagEnd::List(_)) => {
                finish(&mut row, &mut result);
                lists.pop();
            }
            Event::Start(Tag::Item) => {
                finish(&mut row, &mut result);
                row.depth = lists.len().saturating_sub(1).min(6);
                row.text = if let Some(Some(n)) = lists.last_mut() {
                    let prefix = format!("{}. ", *n);
                    *n = n.saturating_add(1);
                    prefix
                } else {
                    "• ".into()
                };
            }
            Event::Start(Tag::CodeBlock(_)) => {
                finish(&mut row, &mut result);
                row.code = true;
            }
            Event::Start(Tag::BlockQuote(_)) => {
                finish(&mut row, &mut result);
                row.emphasis = true;
                row.text.push_str("│ ");
            }
            Event::Start(Tag::Strong) => bold += 1,
            Event::End(TagEnd::Strong) => bold = bold.saturating_sub(1),
            Event::Start(Tag::Emphasis) => italic += 1,
            Event::End(TagEnd::Emphasis) => italic = italic.saturating_sub(1),
            Event::Start(Tag::Strikethrough) => strike += 1,
            Event::End(TagEnd::Strikethrough) => strike = strike.saturating_sub(1),
            Event::Text(ref t)
            | Event::Code(ref t)
            | Event::Html(ref t)
            | Event::InlineHtml(ref t) => {
                let code = matches!(event, Event::Code(_)) || row.code;
                if row.spans.is_empty() && !row.text.is_empty() {
                    row.spans.push(Span {
                        text: row.text.clone(),
                        strong: false,
                        code: false,
                        emphasis: false,
                        strike: false,
                    });
                }
                row.text.push_str(t);
                row.spans.push(Span {
                    text: t.to_string(),
                    strong: bold > 0,
                    code,
                    emphasis: italic > 0,
                    strike: strike > 0,
                });
            }
            Event::End(TagEnd::CodeBlock) => {
                if row.text.ends_with('\n') {
                    row.text.pop();
                }
                finish(&mut row, &mut result);
            }
            Event::End(
                TagEnd::Heading(_) | TagEnd::Paragraph | TagEnd::Item | TagEnd::BlockQuote(_),
            )
            | Event::HardBreak
            | Event::SoftBreak => finish(&mut row, &mut result),
            Event::Rule => {
                finish(&mut row, &mut result);
                result.push(Row {
                    text: "────────".into(),
                    ..Default::default()
                });
            }
            _ => {}
        }
        if result.len() > 512 {
            return vec![Row {
                text: text.into(),
                ..Default::default()
            }];
        }
    }
    finish(&mut row, &mut result);
    result
}
pub fn plain(text: &str) -> String {
    rows(text)
        .iter()
        .map(|r| format!("{}{}", "  ".repeat(r.depth), r.text))
        .collect::<Vec<_>>()
        .join("\n")
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn code_lists_and_plain_copy() {
        let md = "# Заголовок\n1. **Раз**\n   - два\n\n2 * 3 = 6\n\n```\n  x ** 2\n```";
        let parts = rows(md);
        assert!(parts[0].strong);
        assert!(parts[1].spans.iter().any(|s| s.strong));
        assert_eq!(parts[2].depth, 1);
        assert!(parts.last().unwrap().code);
        assert_eq!(plain(md), "Заголовок\n1. Раз\n  • два\n2 * 3 = 6\n  x ** 2");
        assert_eq!(plain("[Подпись](https://example.invalid/)"), "Подпись");
    }
}
