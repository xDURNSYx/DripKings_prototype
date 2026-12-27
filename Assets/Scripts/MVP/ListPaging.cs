namespace DripKings.MVP
{
    /// <summary>
    /// How a list longer than a screen is cut into pages. Pure arithmetic over a count, a
    /// capacity and a page index: no Unity types, no catalogue, no screen.
    ///
    /// <para><b>Why this is its own file.</b> Five lists on the tablet were hand-laid at a
    /// fixed row count, two of them clamping with a <c>Mathf.Min</c> and three drawing every
    /// listing and trusting the catalogue to stay short. Both are the same mistake with
    /// opposite symptoms - a clamp hides a listing a player owns, and no clamp draws it
    /// through the footer rule - and both come of the window being computed where the rows
    /// are drawn. Computed here, once, the window is the same statement on all five screens
    /// and can be swept against counts no catalogue has yet.</para>
    ///
    /// <para><b>Capacity is derived, not typed.</b> <see cref="RowCapacity"/> works out how
    /// many rows of a given geometry fit above a ceiling, so moving a row step or a footer
    /// rule moves the capacity with it. The number this replaced was a literal 3 with the
    /// arithmetic written out in a comment beside it, which is the drift this project has
    /// factored out of tab rows and nav rows already.</para>
    /// </summary>
    public static class ListPaging
    {
        /// <summary>
        /// How many rows of a geometry fit above a ceiling: the first row sits at
        /// <paramref name="top"/>, each is <paramref name="height"/> tall, and they step by
        /// <paramref name="step"/>. At least one, always - a screen that can draw no rows at
        /// all is a geometry bug and returning nought would hide it behind an empty page.
        /// </summary>
        public static int RowCapacity(float top, float step, float height, float ceiling)
        {
            if (step <= 0f) return 1;
            float room = ceiling - top - height;
            if (room < 0f) return 1;
            return (int)(room / step) + 1;
        }

        /// <summary>
        /// How many pages a list of <paramref name="count"/> items runs to. At least one: an
        /// empty list is one empty page, not nought pages, so a page index is always valid
        /// and a caller never has to special-case the empty case.
        /// </summary>
        public static int PageCount(int count, int capacity)
        {
            if (capacity < 1 || count <= capacity) return 1;
            return (count + capacity - 1) / capacity;
        }

        /// <summary>
        /// The page a reader is actually on, which is not always the page they asked for.
        /// Clamped against the list as it stands now rather than as it stood when the page
        /// was turned: a catalogue that shrinks - a part sold, a listing withdrawn - must not
        /// strand a player on a page that is gone, and clamping on read rather than on write
        /// is what makes that true without the lists having to tell the pager they changed.
        /// </summary>
        public static int ClampPage(int page, int count, int capacity)
        {
            int pages = PageCount(count, capacity);
            if (page < 0) return 0;
            return page >= pages ? pages - 1 : page;
        }

        /// <summary>The index in the whole list of the first row drawn on a page.</summary>
        public static int FirstRow(int page, int count, int capacity)
        {
            if (capacity < 1) return 0;
            return ClampPage(page, count, capacity) * capacity;
        }

        /// <summary>
        /// How many rows a page draws. The last page is short, and an empty list draws none -
        /// which is why a screen asks this rather than assuming the capacity.
        /// </summary>
        public static int RowsOnPage(int page, int count, int capacity)
        {
            if (capacity < 1 || count <= 0) return 0;
            int remaining = count - FirstRow(page, count, capacity);
            return remaining < capacity ? remaining : capacity;
        }

        /// <summary>Whether a page has one before it.</summary>
        public static bool HasPrevious(int page, int count, int capacity) =>
            ClampPage(page, count, capacity) > 0;

        /// <summary>Whether a page has one after it.</summary>
        public static bool HasNext(int page, int count, int capacity) =>
            ClampPage(page, count, capacity) < PageCount(count, capacity) - 1;

        /// <summary>
        /// What the pager says about where the reader is: pages counted from one, because a
        /// page index is a programmer's number and "1 / 3" is a reader's.
        /// </summary>
        public static string Label(int page, int count, int capacity) =>
            (ClampPage(page, count, capacity) + 1) + " / " + PageCount(count, capacity);
    }
}
