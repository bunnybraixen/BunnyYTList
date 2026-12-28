// The small icon is decorative: the name is always next to it.
export default function Brand({ large }: { large?: boolean }) {
  return (
    <h1 className={`flex items-center font-extrabold tracking-tight ${large ? "gap-3 text-3xl" : "gap-2"}`}>
      {/* eslint-disable-next-line @next/next/no-img-element */}
      <img src="/icons/icon.svg" alt="" className={large ? "size-14 rounded-2xl shadow-card" : "size-7 rounded-lg"} />
      <span>
        Bunny<span className="text-accent">YTList</span>
      </span>
    </h1>
  );
}
