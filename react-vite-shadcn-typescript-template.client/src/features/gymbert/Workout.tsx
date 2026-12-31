import { ChevronDown, Dumbbell, Trophy } from "lucide-react"

type Stats = { sets: number, reps: number, kg: number | null, topReps: number, estimate: number | null, volume: number | null }
type Lift = { name: string, current: Stats, previous: Stats | null, record: string | null, evidence: string | null, previousDate: string | null }
export type Card = { title: string, date: string, exercises: Lift[] }

function top(s: Stats) {
  return s.kg == null ? s.topReps + " reps" : s.kg + " kg × " + s.topReps
}
function date(iso: string) {
  return new Date(iso).toLocaleDateString(undefined, { month: "short", day: "numeric" })
}
function kg(n: number | null) {
  return n == null ? "—" : n.toLocaleString() + " kg"
}

export function Workout({ card }: {card: Card}) {
  return <section className="workout">
    <div><Dumbbell size={20}/><strong>{card.title}</strong><small>{date(card.date)}</small></div>
    {card.exercises.map(({name, current, previous, record, evidence, previousDate}, i) =>
      <details key={i}>
        <summary>
          <span>{name}{record && <b><Trophy size={13}/>{record}</b>}</span>
          <span>{top(current)} <ChevronDown size={15}/></span>
        </summary>
        {previous && previousDate ? <table>
          <thead><tr><th>Working sets</th><th>{date(previousDate)}</th><th>This lift</th></tr></thead>
          <tbody>
            <tr><td>Top set</td><td>{top(previous)}</td><td>{top(current)}</td></tr>
            <tr><td>Sets / reps</td><td>{previous.sets} / {previous.reps}</td><td>{current.sets} / {current.reps}</td></tr>
            {current.volume != null && <tr><td>Volume</td><td>{kg(previous.volume)}</td><td>{kg(current.volume)}</td></tr>}
            {current.estimate != null && <tr><td>Est. 1RM</td><td>{kg(previous.estimate)}</td><td>{kg(current.estimate)}</td></tr>}
          </tbody>
        </table> : <p>First comparable session · {current.sets} sets · {current.reps} reps</p>}
        {evidence && <p>{evidence}</p>}
      </details>)}
    {!card.exercises.length && <p>No comparable rep sets in this workout.</p>}
  </section>
}
