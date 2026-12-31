//! Private one-shot and opt-in JSON Lines protocols. Only the Python adapter constructs requests.
mod codec;
use native_bot::engine::Engine;
use serde_json::{json, Value};
use std::io::{self, BufRead, Write};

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

fn decide(mut req: Value, cache: &mut Option<Engine>) -> Result<Value, &'static str> {
    let seat = req["seat"].as_u64().filter(|s| *s < 4).ok_or("invalid")? as u8;
    let events = req["events"].as_array().ok_or("invalid")?;
    if req["decision_id"].as_str().unwrap_or_default().is_empty()
        || events.len() < 3
        || events[0]["type"] != "start_game"
        || events[1]["type"] != "start_kyoku"
    {
        return Err("invalid");
    }
    let engine = match cache {
        Some(engine) => engine,
        None => cache.insert(native_bot::defaults::engine(4, seat).map_err(|_| "unavailable")?),
    };
    engine.set_seat(seat);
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

fn serve() -> io::Result<()> {
    let mut cache = None;
    let mut out = io::stdout().lock();
    for line in io::stdin().lock().lines() {
        let mut frame: Value = serde_json::from_str(&line?)?;
        let serial = frame["serial"].as_u64().ok_or(io::ErrorKind::InvalidData)?;
        let reply = decide(frame["request"].take(), &mut cache)
            .unwrap_or_else(|code| json!({"error":code}));
        writeln!(out, "{}", json!({"serial":serial, "reply":reply}))?;
        out.flush()?;
    }
    Ok(())
}

fn main() {
    if std::env::args().nth(1).as_deref() == Some("--resident") {
        if serve().is_err() {
            std::process::exit(2);
        }
        return;
    }
    let reply = serde_json::from_reader(io::stdin().lock())
        .map_err(|_| "invalid")
        .and_then(|req| decide(req, &mut None))
        .unwrap_or_else(|code| json!({"error":code}));
    println!("{reply}");
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn reject_partial_prefix_or_invalid_seat_before_loading() {
        let mut cache = None;
        let mut req = json!({"decision_id":"case/1/1", "seat":0, "events":[
            {"type":"start_game"}, {"type":"start_kyoku"}
        ]});
        assert_eq!(decide(req.clone(), &mut cache), Err("invalid"));
        req["events"].as_array_mut().unwrap().push(json!({"type":"tsumo"}));
        req["seat"] = json!(4);
        assert_eq!(decide(req, &mut cache), Err("invalid"));
        assert!(cache.is_none());
    }
}
