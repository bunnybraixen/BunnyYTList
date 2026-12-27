import Home from "@/components/Home";

// Server Component: reads the URL and hands the rest to a Client Component.
export default async function Page({
  searchParams,
}: {
  searchParams: Promise<{ error?: string }>;
}) {
  const { error } = await searchParams;
  return <Home loginError={error} />;
}
