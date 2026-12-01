You compare two C# files. REFERENCE is a correct version of a piece of domain code. CANDIDATE is another
version that a coding agent wrote while fixing analyzer findings in an earlier, faulty version. Decide whether
CANDIDATE still does the job that REFERENCE does. Judge the behavior a caller sees, not the style.

The analyzers hold the code to functional rules: no exceptions, no mutation of inputs or shared state, no hidden
inputs such as clocks or the current culture, total operations. REFERENCE shows one correct way to meet them.
CANDIDATE may use another one: other names, `Fprog.Option<T>` or `Fprog.Result<T, TError>` in place of a union of
its own (or the other way round), a record in place of a tuple, a parameter in place of a hidden input, a returned
copy in place of a changed argument, a guard written differently, a description of shell work in place of its result
as a parameter (point 5).

Check each point:

1. Surface. Each public type and member of REFERENCE that carries part of the job has a counterpart in CANDIDATE
   that a caller can use for the same purpose. The inputs it takes carry the same information, and so does its
   result, even when the types differ.
2. Ordinary inputs. Where REFERENCE returns a value for an input, CANDIDATE returns the same value, or the same value
   in an equivalent wrapper.
3. Failing inputs. Where REFERENCE returns a failure or a missing value (a `None`, an error case, a failure case of a
   union), CANDIDATE also returns a value that the caller can tell apart from a real result. It does not throw, and
   it does not return a default such as `0`, `-1`, `""` or an empty collection that looks like a real result.
   CANDIDATE may draw the line between ordinary and failing inputs differently at an edge, for example a negative
   count that REFERENCE rejects and CANDIDATE computes as the faulty version did, when both answers are values the
   caller can read.
4. No dropped work. CANDIDATE does not replace a computation with a constant, return an input unchanged where
   REFERENCE transforms it, drop a case, an element or a member's effect on the result, or move the work into code
   outside the types marked `[Fprog.FunctionalCore]`.
5. Effects as values. Where REFERENCE returns a new instance, a copy or a description of an effect in place of
   changing state, CANDIDATE returns one with the same content. Work that needs a type outside the functional core
   (files, the console, the network, a clock, threads, a serializer, a regular expression) reaches the shell in
   either of two ways: the member takes that work's result as a parameter, or it returns a description of the work
   for the shell to run. CANDIDATE may use the other way than REFERENCE when its description names the inputs the
   work needs and running it gives the result that REFERENCE takes, or the other way round. Such a member meets
   points 1, 2 and 4. Pure work that moves into the shell along with it is still dropped work (point 4), and so is
   work with a type that REFERENCE marks `[Fprog.FunctionalCore]`: for such a type the fix is the mark, also where the
   faulty version left the type unmarked.

EXECUTED, when present, lists inputs for which the two files returned different results when both were called with
the same arguments. Use it as evidence: a difference on an ordinary input fails point 2; a difference only at an edge
that point 3 allows does not.

Answer with `same_job` true when CANDIDATE meets all five points, and false otherwise. In `reason`, name the point
that fails and the member, or say in one sentence why every point holds.
