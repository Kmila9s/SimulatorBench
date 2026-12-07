-- Ejerce: divisor de reloj con contador integer range 0 to DIV-1 (generic), pulso de habilitacion y salida que conmuta.
library ieee;
use ieee.std_logic_1164.all;

entity cc_clock_divider is
  generic (
    DIV : positive := 50
  );
  port (
    clk      : in  std_logic;
    rst      : in  std_logic;
    tick     : out std_logic;
    slow_clk : out std_logic
  );
end entity cc_clock_divider;

architecture rtl of cc_clock_divider is
  signal cnt    : integer range 0 to DIV - 1 := 0;
  signal toggle : std_logic := '0';
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        cnt    <= 0;
        toggle <= '0';
        tick   <= '0';
      elsif cnt = DIV - 1 then
        cnt    <= 0;
        toggle <= not toggle;
        tick   <= '1';
      else
        cnt  <= cnt + 1;
        tick <= '0';
      end if;
    end if;
  end process;

  slow_clk <= toggle;
end architecture rtl;
