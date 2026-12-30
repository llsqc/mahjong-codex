from collections.abc import Mapping

from .core import Record, array, check, fields, integer, label, probability, seat
from .state import Action, State


def ids(values):
    result = [label(x) for x in array(values)]
    check(len(result) == len(set(result)), "duplicate_id")
    return set(result)


class Fact(Record):
    text: str
    precision: str
    actor: int | None
    action_id: str | None

    __slots__ = ()

    @staticmethod
    def validate(d):
        fields(d, "text precision actor action_id")
        label(d["text"])
        check(d["precision"] in ("exact", "estimate"), "precision")
        if d["actor"] is not None:
            seat(d["actor"])
        if d["action_id"] is not None:
            label(d["action_id"])


class Reference(Record):
    decision_id: str
    action_id: str
    ranked: tuple[str, ...]

    __slots__ = ()

    @staticmethod
    def validate(d):
        fields(d, "decision_id action_id ranked", "probabilities")
        label(d["decision_id"])
        label(d["action_id"])
        ranked = ids(d["ranked"])
        check(ranked and d["ranked"][0] == d["action_id"], "first")
        if "probabilities" in d:
            probs = d["probabilities"]
            check(type(probs) is dict and probs.keys() <= ranked, "probabilities")
            for p in probs.values():
                probability(p)
            check(sum(probs.values()) <= 1 + 1e-6, "probability_sum")


class Answer(Record):
    decision_id: str
    action_id: str
    fact_ids: tuple[str, ...]
    reason: str

    __slots__ = ()

    @staticmethod
    def validate(d):
        fields(d, "decision_id action_id fact_ids reason")
        label(d["decision_id"])
        label(d["action_id"])
        ids(d["fact_ids"])
        check(len(label(d["reason"])) <= 80, "reason")


def index_actions(state, actions):
    index = {}
    for action in actions:
        state.validate_action(action)
        check(action.id not in index, "duplicate_action_id")
        index[action.id] = action.signature()
    check(index and len(index) == len(set(index.values())), "action_set")
    return index


class Request(Record):
    """Candidate validation alone never certifies a complete legal set."""
    schema_version: int
    decision_id: str
    mode: str
    play_style: str
    state: State
    actions: tuple[Action, ...]
    facts: Mapping[str, Fact | str]
    akagi: Reference

    __slots__ = ()

    @staticmethod
    def validate(d):
        fields(d, "schema_version decision_id mode state actions facts akagi", "play_style")
        integer(d["schema_version"], 1, 1)
        check(d["mode"] == "deep", "mode")
        check(d.get("play_style") is None or type(d["play_style"]) is str, "play_style")
        if d.get("play_style") not in ("safe", "high_value", "balanced"):
            d["play_style"] = "balanced"
        parts = label(d["decision_id"]).split("/")
        check(len(parts) == 3 and all(x.strip() for x in parts)
              and parts[-1].isascii() and parts[-1].isdigit(), "decision_id")
        d["state"] = State(d["state"])
        d["actions"] = [Action(a) for a in array(d["actions"])]
        index = index_actions(d["state"], d["actions"])
        check(type(d["facts"]) is dict, "facts")
        facts = {}
        for key, value in d["facts"].items():
            if type(value) is str:
                facts[label(key)] = label(value)
            else:
                fact = Fact(value)
                check(fact.action_id is None or fact.action_id in index, "fact_action")
                facts[label(key)] = fact
        d["facts"] = facts
        ref = d["akagi"] = Reference(d["akagi"])
        check(ref.decision_id == d["decision_id"] and set(ref.ranked) <= index.keys(), "reference")

    @classmethod
    def from_fixture(cls, data):
        check(type(data) is dict, "fixture")
        return cls({k: v for k, v in data.items() if k not in ("answer", "deadline_ms")})

    def validate_complete(self, legal_actions, *, require_full_ranking=False):
        """Caller supplies an independent, trusted enumeration for this snapshot."""
        check(isinstance(legal_actions, (list, tuple)), "legal_actions")
        check(None not in self.state.hand, "unknown_hand")
        expected = index_actions(self.state, legal_actions)
        check(index_actions(self.state, self.actions) == expected, "legal_set")
        if require_full_ranking:
            check(set(self.akagi.ranked) == expected.keys(), "partial_ranking")

    def validate_answer(self, answer):
        check(isinstance(answer, Answer) and answer.decision_id == self.decision_id, "decision")
        check(answer.action_id in {a.id for a in self.actions}, "answer_action")
        check(set(answer.fact_ids) <= self.facts.keys(), "answer_fact")
