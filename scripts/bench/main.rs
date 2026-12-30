#[allow(dead_code)]
#[path = "../../src/akagi/codec.rs"]
mod codec;
use serde_json::{json, Value};
use std::io::{self, BufRead};
use std::time::Instant;

fn main() {
    let mut engine = native_bot::defaults::engine(4, 0).unwrap();
    for line in io::stdin().lock().lines() {
        let case: Value = serde_json::from_str(&line.unwrap()).unwrap();
        let start = Instant::now();
        engine.reset();
        for event in case["events"].as_array().unwrap() {
            assert!(engine.feed_line(&event.to_string()));
        }
        let d = engine.decide().unwrap().unwrap();
        assert!(!d.forced && d.logits.len() == 82 && d.logits.iter().all(|x| x.is_finite()));
        assert_eq!(d.action, d.candidates[0].0);
        let ranked: Vec<_> = d.candidates.iter()
            .map(|(a, _)| codec::signature(a, 0).unwrap()).collect();
        println!("{}", json!({"id":case["id"], "ranked":ranked, "us":start.elapsed().as_micros()}));
    }
}
