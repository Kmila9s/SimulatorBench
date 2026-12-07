-- Ejerce: funciones booleanas en forma de suma de productos de 4 y 5 entradas (mayoria, f(a,b,c,d) minimizada, alarma).
library ieee;
use ieee.std_logic_1164.all;

entity sp_bool_funcs is
  port (
    a, b, c, d, e : in  std_logic;
    majority3     : out std_logic;
    majority5     : out std_logic;
    f1            : out std_logic;
    alarm         : out std_logic
  );
end entity sp_bool_funcs;

architecture rtl of sp_bool_funcs is
begin
  majority3 <= (a and b) or (a and c) or (b and c);

  majority5 <= (a and b and c) or (a and b and d) or (a and b and e) or
               (a and c and d) or (a and c and e) or (a and d and e) or
               (b and c and d) or (b and c and e) or (b and d and e) or
               (c and d and e);

  -- f1 = sum m(1,3,4,7,9,11,12,14)
  f1 <= (not b and d) or
        (b and not c and not d) or
        (not a and b and c and d) or
        (a and b and c and not d);

  -- alarma: puerta abierta (a) con sistema armado (b), o sensor de humo (c) sin modo prueba (d), o panico (e)
  alarm <= (a and b) or (c and not d) or e;
end architecture rtl;
