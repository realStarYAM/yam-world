using System;
using System.Collections.Generic;

namespace Yam
{
    /// Règles du jeu de fusion de tuiles sur une grille de 4 cases sur 4.
    /// Le tirage dépend du jeton de la partie : l'autorité peut rejouer les coups et vérifier la victoire.
    public class Fusion
    {
        public const int Side = 4, Goal = 11; // 2 puissance 11 = 2048
        public const string Ways = "hbgd"; // haut, bas, gauche, droite
        public const int Most = 20000; // coups gardés au plus

        public readonly int[] Cells = new int[Side * Side]; // puissance de 2, 0 pour une case vide
        public int Score { get; private set; }
        public int Fresh { get; private set; } = -1; // dernière tuile apparue
        public bool Won { get; private set; }
        uint _r;

        public Fusion(string token)
        {
            _r = 2166136261;
            foreach (char c in token) _r = (_r ^ c) * 16777619;
            if (_r == 0) _r = 1;
            Add();
            Add();
        }

        public Fusion(Fusion f)
        {
            Array.Copy(f.Cells, Cells, Cells.Length);
            (_r, Score, Fresh, Won) = (f._r, f.Score, f.Fresh, f.Won);
        }

        uint Next(uint n)
        {
            _r ^= _r << 13;
            _r ^= _r >> 17;
            _r ^= _r << 5;
            return _r % n;
        }

        void Add()
        {
            var free = new List<int>();
            for (int i = 0; i < Cells.Length; i++) if (Cells[i] == 0) free.Add(i);
            if (free.Count == 0) return;
            Fresh = free[(int)Next((uint)free.Count)];
            Cells[Fresh] = Next(10) == 0 ? 2 : 1;
        }

        /// Case numéro `k` de la ligne `line`, en partant du bord vers lequel on pousse.
        static int At(char way, int line, int k) => way == 'h' ? k * Side + line : way == 'b' ? (Side - 1 - k) * Side + line : way == 'g' ? line * Side + k : line * Side + Side - 1 - k;

        /// Pousse les tuiles. Rend la case d'arrivée de chaque case de départ, ou null si rien ne bouge.
        public int[] Push(char way)
        {
            if (Ways.IndexOf(way) < 0) return null;
            var to = new int[Cells.Length];
            var now = new int[Cells.Length];
            bool moved = false;
            for (int line = 0; line < Side; line++)
            {
                int put = -1;
                bool merged = true;
                for (int k = 0; k < Side; k++)
                {
                    int from = At(way, line, k), v = Cells[from];
                    to[from] = from;
                    if (v == 0) continue;
                    if (!merged && now[At(way, line, put)] == v)
                    {
                        merged = true;
                        now[At(way, line, put)]++;
                        Score += 1 << v + 1;
                        Won |= v + 1 >= Goal;
                    }
                    else
                    {
                        put++;
                        merged = false;
                        now[At(way, line, put)] = v;
                    }
                    to[from] = At(way, line, put);
                    moved |= to[from] != from;
                }
            }
            if (!moved) return null;
            Array.Copy(now, Cells, now.Length);
            Add();
            return to;
        }

        public bool Stuck
        {
            get
            {
                for (int i = 0; i < Cells.Length; i++)
                {
                    if (Cells[i] == 0) return false;
                    if (i % Side < Side - 1 && Cells[i] == Cells[i + 1]) return false;
                    if (i / Side < Side - 1 && Cells[i] == Cells[i + Side]) return false;
                }
                return true;
            }
        }

        /// Rejoue une partie. Null si un coup est impossible.
        public static Fusion Replay(string token, string moves)
        {
            if (moves.Length > Most) return null;
            var f = new Fusion(token);
            foreach (char c in moves) if (f.Push(c) == null) return null;
            return f;
        }
    }
}
