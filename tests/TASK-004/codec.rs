#[path = "../../src/akagi/codec.rs"]
mod codec;
use codec::{internal, mjai, signature};
use native_bot::engine::BotAction::*;
use serde_json::json;

#[test]
fn tiles_round_trip() {
    for suit in ['m', 'p', 's', 'z'] {
        for n in if suit == 'z' { 1..=7 } else { 0..=9 } {
            let tile = format!("{n}{suit}");
            assert_eq!(internal(mjai(&tile).unwrap()), Some(tile.as_str()));
        }
    }
    assert_eq!(internal("5mr"), Some("0m"));
    assert_eq!(mjai("6z"), Some("F"));
    for t in ["?", "0z", "8z", "5zR", "10m", ""] {
        assert!(internal(t).is_none() && mjai(t).is_none());
    }
}

#[test]
fn distinguish_chi_and_red() {
    let chi = |a: &str, b: &str| signature(&Chi {
        target: 3, pai: "4m".into(), consumed: vec![a.into(), b.into()]
    }, 0);
    assert_eq!(chi("5mr","3m"), chi("3m","5mr"));
    assert_ne!(chi("5mr","3m"), chi("5m","3m"));
    assert_ne!(chi("5mr","3m"), chi("5mr","6m"));
    assert_eq!(chi("5mr","6m").unwrap()["consumed"], json!(["0m","6m"]));
    assert!(chi("?","3m").is_none());
}

#[test]
fn ambiguous_or_unsupported() {
    assert!(signature(&Reach { pai: String::new() }, 0).is_none());
    assert!(signature(&Kyushu, 0).is_none());
    assert!(signature(&Kita, 0).is_none());
    assert!(signature(&Hora { target: 4 }, 0).is_none());
    assert_eq!(signature(&Hora { target: 2 }, 2).unwrap()["kind"], "tsumo");
    assert_eq!(signature(&Hora { target: 2 }, 1).unwrap()["kind"], "ron");
    assert_eq!(signature(&Pass, 1).unwrap()["kind"], "pass");
}

#[test]
fn meld_identity_and_discard_binding() {
    let pon = vec!["5pr".into(), "5p".into(), "5p".into()];
    let kakan = Kakan { pai: "5p".into(), consumed: pon.clone() };
    assert_eq!(signature(&kakan, 0).unwrap(),
        json!({"kind":"kakan","tile":"5p","consumed":["0p","5p","5p"]}));
    let open = Daiminkan { target: 2, pai: "5p".into(), consumed: pon.clone() };
    assert_eq!(signature(&open, 0).unwrap()["target"], 2);
    let mut four = pon;
    four.push("5p".into());
    assert_eq!(signature(&Ankan { consumed: four }, 0).unwrap()["kind"], "ankan");
    let call = Pon { target: 2, pai: "P".into(), consumed: vec!["P".into(), "P".into()] };
    assert_eq!(signature(&call, 0).unwrap()["tile"], "5z");
    assert!(signature(&call, 2).is_none());
    assert_eq!(signature(&Reach { pai: "5sr".into() }, 0).unwrap(),
        json!({"kind":"riichi","tile":"0s"}));
    let discard = |tsumogiri| signature(&Dahai { pai: "5s".into(), tsumogiri }, 0);
    assert_ne!(discard(true), discard(false));
}
