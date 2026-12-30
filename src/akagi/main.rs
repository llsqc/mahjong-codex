mod codec;
use native_bot::engine::{BotAction, Decision, Engine};
use serde_json::json;
use std::time::Instant;

// Synthetic first draw only. Never accept raw game logs or opponent hands.
fn probe(engine: &mut Engine, format: &str, wind: &str) -> Decision {
    assert!(matches!((format, wind), ("east_only" | "hanchan", "E") | ("hanchan", "S")));
    engine.reset();
    let hidden = ["?"; 13];
    let hand = ["1m","2m","3m","4m",codec::mjai("0m").unwrap(),"7m","3p","4p","5p","6s","7s","P","P"];
    // Match duration is local metadata. The upstream engine only sees the round.
    let events = [
        json!({"type":"start_game","names":["a","b","c","d"]}),
        json!({"type":"start_kyoku","bakaze":wind,"kyoku":1,"oya":0,
            "dora_marker":"2p","honba":0,"kyotaku":0,"scores":[25000,25000,25000,25000],
            "tehais":[hand,hidden,hidden,hidden]}),
        json!({"type":"tsumo","actor":0,"pai":"9m"}),
    ];
    for event in events {
        assert!(engine.feed_line(&event.to_string()));
    }
    let d = engine.decide().unwrap().expect("expected dealer decision");
    assert_eq!(d.logits.len(), 82);
    assert!(d.logits.iter().all(|x| x.is_finite()));
    assert!(!d.forced);
    assert_eq!(d.action, d.candidates[0].0);
    for (action, p) in &d.candidates {
        assert!((0.0..=1.0).contains(p));
        match action {
            BotAction::Dahai { pai, tsumogiri } => {
                assert!(if *tsumogiri { pai == "9m" } else { hand.contains(&pai.as_str()) });
            }
            _ => panic!("unexpected action in synthetic non-tenpai hand"),
        }
    }
    d
}

fn main() {
    let start = Instant::now();
    let mut engine = native_bot::defaults::engine(4, 0).unwrap();
    println!("load_ms={}", start.elapsed().as_millis());
    let mut results = Vec::new();
    for (i, (format, wind)) in [("east_only","E"), ("hanchan","S"), ("hanchan","E")]
        .into_iter().enumerate()
    {
        let t = Instant::now();
        let d = probe(&mut engine, format, wind);
        let ranked: Vec<_> = d.candidates.iter().map(|(a,p)| (codec::signature(a,0).unwrap(),p)).collect();
        println!("synthetic/{i}/1 {format} {wind}1 ms={} {}", t.elapsed().as_millis(), json!(ranked));
        results.push(d.logits);
    }
    assert_eq!(results[0], results[2], "identical east inputs after reset");
    assert_ne!(results[0], results[1], "wind should affect logits");
}
