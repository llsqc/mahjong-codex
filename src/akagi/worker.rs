//! Private one-shot protocol. Only the Python adapter constructs requests.
mod codec;
use serde_json::{json, Value};
use std::io;

fn translate(value: &mut Value) -> Option<()> {
    if let Some(items) = value.as_array_mut() {
        for item in items {
            translate(item)?;
        }
    } else if value != "?" {
        *value = json!(codec::mjai(value.as_str()?)?);
    }
    Some(())
}

fn decide(mut req: Value) -> Result<Value, &'static str> {
    let seat = req["seat"].as_u64().filter(|s| *s < 4).ok_or("invalid")? as u8;
    let mut engine = native_bot::defaults::engine(4, seat).map_err(|_| "unavailable")?;
    engine.reset();
    for row in req["events"].as_array_mut().ok_or("invalid")? {
        for key in ["tehais", "dora_marker", "pai", "consumed"] {
            if let Some(value) = row.get_mut(key) {
                translate(value).ok_or("invalid")?;
            }
        }
        if !engine.feed_line(&row.to_string()) {
            return Err("unsupported");
        }
    }
    let d = engine.decide().map_err(|_| "unavailable")?.ok_or("unsupported")?;
    if d.logits.len() != 82 || !d.logits.iter().all(|v| v.is_finite())
        || d.candidates.first().map(|c| &c.0) != Some(&d.action)
    {
        return Err("invalid");
    }
    let first = codec::signature(&d.action, seat).ok_or("unsupported")?;
    // A secondary Reach can lack its discard. Preserve its slot as null.
    let ranked: Vec<_> = d.candidates.iter().map(|(a, _)| codec::signature(a, seat)).collect();
    Ok(json!({"decision_id":req["decision_id"], "first":first, "ranked":ranked}))
}

fn main() {
    let reply = serde_json::from_reader(io::stdin().lock())
        .map_err(|_| "invalid")
        .and_then(decide)
        .unwrap_or_else(|code| json!({"error":code}));
    println!("{reply}");
}
