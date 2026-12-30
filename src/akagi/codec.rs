//! Partial action signatures for comparison with a trusted legal set.
//! These are not contract Actions or a Reference. Never synthesize an action ID.
use native_bot::engine::BotAction;
use serde_json::{json, Value};

const SPECIAL: [(&str, &str); 10] = [
    ("0m", "5mr"), ("0p", "5pr"), ("0s", "5sr"),
    ("1z", "E"), ("2z", "S"), ("3z", "W"), ("4z", "N"),
    ("5z", "P"), ("6z", "F"), ("7z", "C"),
];

fn normal(tile: &str) -> bool {
    matches!(tile.as_bytes(), [b'1'..=b'9', b'm' | b'p' | b's'])
}

pub fn mjai(tile: &str) -> Option<&str> {
    if normal(tile) { return Some(tile); }
    SPECIAL.iter().find(|x| x.0 == tile).map(|x| x.1)
}

pub fn internal(tile: &str) -> Option<&str> {
    if normal(tile) { return Some(tile); }
    SPECIAL.iter().find(|x| x.1 == tile).map(|x| x.0)
}

fn tiles(input: &[String], count: usize) -> Option<Vec<&str>> {
    if input.len() != count { return None; }
    let mut out = input.iter().map(|t| internal(t)).collect::<Option<Vec<_>>>()?;
    out.sort_unstable();
    Some(out)
}

pub fn signature(a: &BotAction, seat: u8) -> Option<Value> {
    use BotAction::*;
    if seat > 3 { return None; }
    Some(match a {
        Dahai { pai, tsumogiri } =>
            json!({"kind":"discard","tile":internal(pai)?,"tsumogiri":tsumogiri}),
        Reach { pai } => json!({"kind":"riichi","tile":internal(pai)?}),
        Chi { target, pai, consumed } | Pon { target, pai, consumed }
        | Daiminkan { target, pai, consumed } => {
            if *target > 3 || *target == seat { return None; }
            let (kind, n) = match a {
                Chi { .. } if *target == (seat + 3) % 4 => ("chi", 2),
                Pon { .. } => ("pon", 2),
                Daiminkan { .. } => ("daiminkan", 3),
                _ => return None,
            };
            json!({"kind":kind,"target":target,"tile":internal(pai)?,"consumed":tiles(consumed,n)?})
        }
        Ankan { consumed } => json!({"kind":"ankan","consumed":tiles(consumed,4)?}),
        Kakan { pai, consumed } =>
            json!({"kind":"kakan","tile":internal(pai)?,"consumed":tiles(consumed,3)?}),
        Hora { target } if *target < 4 => {
            let kind = if *target == seat { "tsumo" } else { "ron" };
            json!({"kind":kind,"target":target})
        }
        Pass => json!({"kind":"pass"}),
        _ => return None,
    })
}
